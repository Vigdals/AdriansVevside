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
    private const int MaxFeedSize = 2_000_000;
    public const int RefreshIntervalSeconds = 60;

    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, SemaphoreSlim> refreshLocks = new();

    public async Task<IReadOnlyList<WowNewsFeed>> GetNewsAsync(CancellationToken cancellationToken) =>
        await Task.WhenAll(WowNewsCatalog.Sources.Select(source => GetSourceAsync(source, cancellationToken)));

    private async Task<WowNewsFeed> GetSourceAsync(WowNewsSource source, CancellationToken cancellationToken)
    {
        var currentKey = $"WowNews:{source.Key}:Current";
        var lastSuccessKey = $"WowNews:{source.Key}:LastSuccess";
        var refreshLock = refreshLocks.GetOrAdd(source.Key, _ => new SemaphoreSlim(1, 1));
        if (cache.TryGetValue<WowNewsFeed>(currentKey, out var current) && current is not null)
            return current;

        await refreshLock.WaitAsync(cancellationToken);
        try
        {
            if (cache.TryGetValue<WowNewsFeed>(currentKey, out current) && current is not null)
                return current;

            try
            {
                var articles = await ReadFeedAsync(source, cancellationToken);
                var feed = new WowNewsFeed(source, articles, DateTimeOffset.UtcNow, true);
                cache.Set(lastSuccessKey, feed, TimeSpan.FromHours(24));
                cache.Set(currentKey, feed, TimeSpan.FromSeconds(RefreshIntervalSeconds));
                return feed;
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested &&
                ex is HttpRequestException or OperationCanceledException or XmlException or IOException or InvalidDataException)
            {
                logger.LogWarning(ex, "Could not read WoW RSS feed {Source}", source.Key);
                var previous = cache.Get<WowNewsFeed>(lastSuccessKey);
                var fallback = new WowNewsFeed(source, previous?.Articles ?? [],
                    previous?.LoadedAt, false);
                // Avoid hammering Wowhead during an outage.
                cache.Set(currentKey, fallback, TimeSpan.FromMinutes(1));
                return fallback;
            }
        }
        finally
        {
            refreshLock.Release();
        }
    }

    private async Task<IReadOnlyList<WowNewsArticle>> ReadFeedAsync(WowNewsSource source, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        using var client = httpClientFactory.CreateClient("wow-news");
        using var response = await client.GetAsync(source.FeedUrl, timeout.Token);
        response.EnsureSuccessStatusCode();

        if (response.Content.Headers.ContentLength is > MaxFeedSize)
            throw new InvalidDataException("WoW RSS response exceeds size limit.");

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
        var articles = ParseArticles(document, source);
        if (articles.Count == 0)
            throw new InvalidDataException("WoW RSS response has no usable articles.");
        return articles;
    }

    internal static IReadOnlyList<WowNewsArticle> ParseArticles(XDocument document, WowNewsSource source)
    {
        return document.Descendants()
            .Where(entry => entry.Name.LocalName is "item" or "entry")
            .Select(entry => ParseArticle(entry, source))
            .OfType<WowNewsArticle>()
            .OrderByDescending(article => article.PublishedAt)
            .DistinctBy(article => article.Url, StringComparer.OrdinalIgnoreCase)
            .Take(100)
            .ToArray();
    }

    private static WowNewsArticle? ParseArticle(XElement entry, WowNewsSource source)
    {
        var title = PlainText(ElementText(entry, "title"), 220);
        var links = entry.Elements().Where(element => element.Name.LocalName == "link");
        var candidate = links.FirstOrDefault(element =>
            (string?)element.Attribute("rel") == "alternate")?.Attribute("href")?.Value
            ?? links.FirstOrDefault(element => element.Attribute("href") is not null)?.Attribute("href")?.Value
            ?? links.FirstOrDefault()?.Value.Trim();

        // External content is untrusted. Only HTTPS links to known source/publisher hosts.
        if (title.Length == 0 ||
            !Uri.TryCreate(candidate, UriKind.Absolute, out var url) ||
            url.Scheme != Uri.UriSchemeHttps ||
            !string.IsNullOrEmpty(url.UserInfo) ||
            !url.IsDefaultPort ||
            !AllowedHost(url.Host, source))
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

        var summary = PlainText(ElementText(entry, "description")
            ?? ElementText(entry, "summary") ?? ElementText(entry, "content"), 16_000);
        var description = summary.Length <= 260 ? summary : summary[..260].TrimEnd() + "…";

        var searchText = string.Join(" ", title, summary, string.Join(" ", categories));
        var topics = Classify(searchText, source);
        var isForever = source.Key != "wowhead" ||
            Matches(searchText, @"\bforever\b") ||
            url.AbsolutePath.StartsWith("/forever/", StringComparison.OrdinalIgnoreCase);
        return new WowNewsArticle(title, description, url.AbsoluteUri,
            topics.Concat(categories).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            publishedAt, source.Key, source.Name, isForever);
    }

    private static bool AllowedHost(string host, WowNewsSource source)
    {
        static bool IsDomain(string host, string domain) =>
            host.Equals(domain, StringComparison.OrdinalIgnoreCase) ||
            host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase);

        var feedHost = new Uri(source.FeedUrl).Host;
        var ownDomain = feedHost.StartsWith("www.", StringComparison.OrdinalIgnoreCase)
            ? feedHost[4..] : feedHost;
        return IsDomain(host, ownDomain) || (source.BlueTracker &&
            (IsDomain(host, "blizzard.com") || IsDomain(host, "youtube.com") ||
             host.Equals("youtu.be", StringComparison.OrdinalIgnoreCase)));
    }

    internal static IReadOnlyList<string> Classify(string text, WowNewsSource source)
    {
        var topics = new List<string>();
        if (source.BlueTracker || Matches(text, @"\b(blue post|blizzard announcement|developer notes?)\b"))
            topics.Add("Blue Posts");
        if (Matches(text, @"\b(raid(?:s|ing)?|boss(?:es)?|barrow deeps|hyjal summit|onyxia|parses?|warcraft logs|world buffs?|attunement)\b"))
            topics.Add("Raiding");
        if (Matches(text, @"\b(pvp|battlegrounds?|honou?r|rank points?|alterac valley|arathi basin|warsong gulch|darkspear islands|grand marshal|high warlord)\b"))
            topics.Add("PvP");
        if (Matches(text, @"\b(paladins?|retribution|ret paladin|shockadin|librams?|seal of|judg[em]?ment|crusader strike|divine storm)\b"))
            topics.Add("Paladin");
        if (Matches(text, @"\b(economy|auction house|gold|craft(?:ing|s|sman)?|professions?|blacksmith(?:ing)?|mining|ores?|arcane crystal|writs?|vendor prices?|recipes?|materials?|consumables?|consumes|elixirs?|flasks?|potions?|herbs?)\b"))
            topics.Add("Economy");
        if (Matches(text, @"\b(hotfix(?:es)?|patch notes?|tuning|buff(?:s|ed)?|nerf(?:s|ed)?|maintenance|bug fixes?|fixed an issue)\b"))
            topics.Add("Hotfixes");
        return topics;
    }

    internal static bool Matches(string text, string pattern) =>
        Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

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
