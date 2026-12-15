using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Extensions.Caching.Memory;
using Adrians.Models;
using Adrians.ViewModels;

namespace Adrians.Services;

public sealed class SecurityNewsService(
    IHttpClientFactory httpClientFactory,
    IMemoryCache cache,
    ILogger<SecurityNewsService> logger)
{
    private const int MaxFeedBytes = 2_000_000;

    public const string NrkTopicUrl = "https://www.nrk.no/nyheter/dataangrep-og-hacking-1.11351804";
    private static readonly SecurityFeed Nrk = new("nrk", "NRK", "Sikkerheit", NrkTopicUrl + ".rss");

    // Fixed allowlist: feed addresses are never supplied by a browser user.
    private static readonly SecurityFeed[] Feeds =
    [
        Nrk,
        new("nsm", "NSM", "Varsel", "https://nsm.no/rss/sarbarhetsvarsler-fra-nsm/"),
        new("cisa", "CISA", "Varsel", "https://www.cisa.gov/cybersecurity-advisories/alerts.xml"),
        new("bleeping", "BleepingComputer", "Sikkerheit", "https://www.bleepingcomputer.com/feed/"),
        new("msrc", "Microsoft MSRC", "Sikkerheit", "https://api.msrc.microsoft.com/update-guide/rss"),
        new("krebs", "Krebs on Security", "Sikkerheit", "https://krebsonsecurity.com/feed/"),
        new("github", "GitHub Security", "Utvikling", "https://github.blog/security/feed/"),
        new("dotnet", ".NET Blog", "Utvikling", "https://devblogs.microsoft.com/dotnet/feed/")
    ];

    public async Task<SecurityNewsViewModel> GetNewsAsync(CancellationToken cancellationToken)
    {
        // A failed feed must never take down the other feeds or the view.
        var results = await Task.WhenAll(
            Feeds.Select(feed => feed == Nrk ? ReadNrkAsync(cancellationToken) : ReadFeedAsync(feed, cancellationToken)));

        var articles = results
            .SelectMany(result => result.Articles)
            .GroupBy(article => article.Url, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .OrderByDescending(article => article.PublishedAt ?? DateTimeOffset.MinValue)
            .Take(180)
            .ToList();

        var sources = results.Select(result => new SecuritySourceStatus(
            result.Feed.Key,
            result.Feed.Name,
            result.Feed.Category,
            result.Feed.Url,
            result.Articles.Count,
            result.Available)).ToList();

        var now = DateTimeOffset.UtcNow;
        return new SecurityNewsViewModel(articles, sources, now, SecurityNewsDigestService.Create(articles, now));
    }

    public async Task<NrkTimelineViewModel> GetNrkAsync(CancellationToken cancellationToken)
    {
        var result = await ReadNrkAsync(cancellationToken);
        var items = result.Articles
            .OrderByDescending(a => a.PublishedAt)
            .DistinctBy(a => a.Url, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        return new NrkTimelineViewModel(items, result.Available);
    }

    private async Task<FeedResult> ReadNrkAsync(CancellationToken cancellationToken)
    {
        if (cache.TryGetValue<FeedResult>(Nrk.Url, out var cached) && cached is not null)
            return cached;

        var result = await ReadFeedAsync(Nrk, cancellationToken);
        cache.Set(Nrk.Url, result, result.Available ? TimeSpan.FromMinutes(5) : TimeSpan.FromSeconds(30));
        return result;
    }

    private async Task<FeedResult> ReadFeedAsync(SecurityFeed feed, CancellationToken cancellationToken)
    {
        try
        {
            using var client = httpClientFactory.CreateClient();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(8));
            client.DefaultRequestHeaders.UserAgent.ParseAdd("AdriansVevside/1.0 (RSS reader)");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/rss+xml, application/atom+xml, application/xml, text/xml");

            using var request = new HttpRequestMessage(HttpMethod.Get, feed.Url);
            // Request a fresh representation even if an upstream intermediary caches RSS.
            request.Headers.CacheControl = new CacheControlHeaderValue
            {
                NoCache = true,
                NoStore = true
            };
            request.Headers.Pragma.ParseAdd("no-cache");

            using var response = await client.SendAsync(
                request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            response.EnsureSuccessStatusCode();

            if (response.Content.Headers.ContentLength is > MaxFeedBytes)
            {
                throw new InvalidDataException("RSS response exceeds size limit.");
            }

            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            using var reader = XmlReader.Create(stream, new XmlReaderSettings
            {
                Async = true,
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = MaxFeedBytes,
                IgnoreComments = true
            });

            var document = await XDocument.LoadAsync(reader, LoadOptions.None, timeout.Token);
            var articles = ParseArticles(document, feed).Take(35).ToList();

            if (articles.Count == 0)
            {
                throw new InvalidDataException("RSS response has no usable articles.");
            }

            return new FeedResult(feed, articles, Available: true);
        }
        catch (Exception ex) when (
            !cancellationToken.IsCancellationRequested &&
            ex is HttpRequestException or OperationCanceledException or XmlException or IOException or InvalidDataException)
        {
            logger.LogWarning(ex, "Could not read security news feed {Feed}", feed.Name);

            // Do not display old articles as if they were fresh.
            return new FeedResult(feed, [], Available: false);
        }
    }

    private static IEnumerable<SecurityArticle> ParseArticles(XDocument document, SecurityFeed feed)
    {
        // Both RSS 2.0 (<item>) and Atom (<entry>) are supported.
        foreach (var entry in document.Descendants()
                     .Where(element => element.Name.LocalName is "item" or "entry"))
        {
            var title = PlainText(ElementText(entry, "title"), 220);
            var url = ArticleUrl(entry);
            if (string.IsNullOrWhiteSpace(title) || url is null)
            {
                continue;
            }

            var description = PlainText(
                ElementText(entry, "description")
                ?? ElementText(entry, "summary")
                ?? ElementText(entry, "content"), 260);

            var dateText = ElementText(entry, "pubDate")
                ?? ElementText(entry, "published")
                ?? ElementText(entry, "updated")
                ?? ElementText(entry, "date");

            DateTimeOffset? publishedAt = DateTimeOffset.TryParse(
                dateText, CultureInfo.InvariantCulture,
                DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.AssumeUniversal,
                out var parsedDate) ? parsedDate.ToUniversalTime() : null;

            yield return new SecurityArticle(
                title, description, url, feed.Key, feed.Name, feed.Category, publishedAt);
        }
    }

    private static string? ArticleUrl(XElement entry)
    {
        var links = entry.Elements().Where(element => element.Name.LocalName == "link");
        var atomLink = links.FirstOrDefault(element =>
            string.Equals((string?)element.Attribute("rel"), "alternate", StringComparison.OrdinalIgnoreCase))
            ?? links.FirstOrDefault(element => element.Attribute("href") is not null);

        var candidate = (string?)atomLink?.Attribute("href")
            ?? links.FirstOrDefault()?.Value.Trim();

        // Do not output javascript:, data:, or other untrusted schemes into hrefs.
        if (!Uri.TryCreate(candidate, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps)
        {
            return null;
        }

        return uri.AbsoluteUri;
    }

    private static string? ElementText(XElement entry, string name) =>
        entry.Elements().FirstOrDefault(element => element.Name.LocalName == name)?.Value;

    private static string PlainText(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var text = WebUtility.HtmlDecode(value);
        text = Regex.Replace(text, "<[^>]*>", " ", RegexOptions.Singleline);
        text = Regex.Replace(text, @"\s+", " ").Trim();

        return text.Length <= maxLength ? text : text[..maxLength].TrimEnd() + "…";
    }

    private sealed record SecurityFeed(string Key, string Name, string Category, string Url);
    private sealed record FeedResult(
        SecurityFeed Feed, List<SecurityArticle> Articles, bool Available);
}

