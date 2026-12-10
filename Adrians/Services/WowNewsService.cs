using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Extensions.Caching.Memory;

namespace Adrians.Services;

public sealed class WowNewsService(
    IHttpClientFactory httpClientFactory,
    IMemoryCache cache,
    ILogger<WowNewsService> logger)
{
    public const string FeedUrl = "https://www.wowhead.com/news/rss/classic-series";
    private const int MaxFeedSize = 2_000_000;
    private const string CurrentKey = "WowNews:Current";
    private const string LastSuccessKey = "WowNews:LastSuccess";
    private readonly SemaphoreSlim refreshLock = new(1, 1);

    public async Task<WowNewsFeed> GetNewsAsync(CancellationToken cancellationToken)
    {
        if (cache.TryGetValue<WowNewsFeed>(CurrentKey, out var current) && current is not null)
            return current;

        await refreshLock.WaitAsync(cancellationToken);
        try
        {
            if (cache.TryGetValue<WowNewsFeed>(CurrentKey, out current) && current is not null)
                return current;

            try
            {
                var articles = await ReadFeedAsync(cancellationToken);
                var feed = new WowNewsFeed(articles, DateTimeOffset.UtcNow, true);
                cache.Set(LastSuccessKey, feed, TimeSpan.FromHours(24));
                cache.Set(CurrentKey, feed, TimeSpan.FromMinutes(5));
                return feed;
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested &&
                ex is HttpRequestException or OperationCanceledException or XmlException or IOException or InvalidDataException)
            {
                logger.LogWarning(ex, "Could not read Wowhead Classic RSS feed");
                var previous = cache.Get<WowNewsFeed>(LastSuccessKey);
                var fallback = new WowNewsFeed(previous?.Articles ?? [],
                    previous?.LoadedAt, false);
                // Avoid hammering Wowhead during an outage.
                cache.Set(CurrentKey, fallback, TimeSpan.FromMinutes(1));
                return fallback;
            }
        }
        finally
        {
            refreshLock.Release();
        }
    }

    private async Task<IReadOnlyList<WowNewsArticle>> ReadFeedAsync(CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        using var client = httpClientFactory.CreateClient("wowhead");
        using var response = await client.GetAsync(FeedUrl, timeout.Token);
        response.EnsureSuccessStatusCode();

        if (response.Content.Headers.ContentLength is > MaxFeedSize)
            throw new InvalidDataException("Wowhead RSS response exceeds size limit.");

        await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
        using var reader = XmlReader.Create(stream, new XmlReaderSettings
        {
            Async = true,
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = MaxFeedSize,
            IgnoreComments = true
        });
        var document = await XDocument.LoadAsync(reader, LoadOptions.None, timeout.Token);
        var articles = ParseArticles(document);
        if (articles.Count == 0)
            throw new InvalidDataException("Wowhead RSS response has no usable articles.");
        return articles;
    }

    internal static IReadOnlyList<WowNewsArticle> ParseArticles(XDocument document)
    {
        return document.Descendants()
            .Where(entry => entry.Name.LocalName is "item" or "entry")
            .Select(ParseArticle)
            .OfType<WowNewsArticle>()
            .OrderByDescending(article => article.PublishedAt)
            .DistinctBy(article => article.Url, StringComparer.OrdinalIgnoreCase)
            .Take(100)
            .ToArray();
    }

    private static WowNewsArticle? ParseArticle(XElement entry)
    {
        var title = PlainText(ElementText(entry, "title"), 220);
        var links = entry.Elements().Where(element => element.Name.LocalName == "link");
        var candidate = links.FirstOrDefault(element =>
            (string?)element.Attribute("rel") == "alternate")?.Attribute("href")?.Value
            ?? links.FirstOrDefault(element => element.Attribute("href") is not null)?.Attribute("href")?.Value
            ?? links.FirstOrDefault()?.Value.Trim();

        // External content is untrusted. Only HTTPS Wowhead article links are shown.
        if (title.Length == 0 ||
            !Uri.TryCreate(candidate, UriKind.Absolute, out var url) ||
            url.Scheme != Uri.UriSchemeHttps ||
            !string.IsNullOrEmpty(url.UserInfo) ||
            !url.IsDefaultPort ||
            !(url.Host.Equals("www.wowhead.com", StringComparison.OrdinalIgnoreCase) ||
              url.Host.Equals("wowhead.com", StringComparison.OrdinalIgnoreCase)))
            return null;

        var categories = entry.Elements()
            .Where(element => element.Name.LocalName == "category")
            .Select(element => PlainText((string?)element.Attribute("term") ?? element.Value, 80))
            .Where(value => value.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(10)
            .ToArray();

        var date = ElementText(entry, "pubDate") ?? ElementText(entry, "published")
            ?? ElementText(entry, "updated") ?? ElementText(entry, "date");
        DateTimeOffset? publishedAt = DateTimeOffset.TryParse(date,
            CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.AssumeUniversal,
            out var parsed) ? parsed.ToUniversalTime() : null;

        var description = PlainText(ElementText(entry, "description")
            ?? ElementText(entry, "summary") ?? ElementText(entry, "content"), 260);

        return new WowNewsArticle(title, description, url.AbsoluteUri, categories, publishedAt);
    }

    private static string? ElementText(XElement entry, string name) =>
        entry.Elements().FirstOrDefault(element => element.Name.LocalName == name)?.Value;

    private static string PlainText(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var text = WebUtility.HtmlDecode(value);
        text = Regex.Replace(text, "<[^>]*>", " ", RegexOptions.NonBacktracking);
        text = Regex.Replace(text, @"\s+", " ", RegexOptions.NonBacktracking).Trim();
        return text.Length <= maxLength ? text : text[..maxLength].TrimEnd() + "…";
    }
}
