using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace Adrians.Services;

internal sealed record IncidentFeed(string Name, Uri Url, bool ExactOnly = false, string? ArticleHost = null);
internal sealed record IncidentReport(Uri Url, string Title, DateOnly Date, bool ExactOnly);
internal sealed record FeedBatch(string Name, IReadOnlyList<IncidentReport> Reports, bool Available);

internal static class IncidentFeeds
{
    internal static readonly IncidentFeed[] Sources =
    [
        new("Digdir", new("https://status.digdir.no/history.rss"), ExactOnly: true),
        new("Digi", new("https://www.digi.no/?lab_viewport=rss")),
        new("NSM", new("https://nsm.no/rss/nyheter-fra-nsm/"), ExactOnly: true),
        new("VG", new("https://www.vg.no/rss/feed")),
        new("Aftenposten", new("https://www.aftenposten.no/rss")),
        new("kode24", new("https://rss.kode24.no/"), ArticleHost: "www.kode24.no"),
        new("NRK", new("https://www.nrk.no/nyheter/dataangrep-og-hacking-1.11351804.rss"))
    ];

    internal static async Task<FeedBatch> FetchAsync(IncidentFeed feed, HttpClient client, ILogger logger, CancellationToken ct)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(8));
            var bytes = await client.GetByteArrayAsync(feed.Url, timeout.Token);
            var reports = Parse(feed, bytes);
            if (reports.Count == 0) throw new InvalidDataException("Ingen lesbare RSS-innlegg");
            return new(feed.Name, reports, true);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested &&
            ex is HttpRequestException or OperationCanceledException or IOException or InvalidDataException or XmlException)
        {
            logger.LogWarning(ex, "Tilleggskjelde utilgjengeleg: {Feed}", feed.Name);
            return new(feed.Name, [], false);
        }
    }

    internal static IReadOnlyList<IncidentReport> Parse(IncidentFeed feed, byte[] bytes)
    {
        using var xml = XmlReader.Create(new MemoryStream(bytes), new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 2_000_000
        });
        var result = new List<IncidentReport>();
        var oslo = TimeZoneInfo.FindSystemTimeZoneById("Europe/Oslo");
        foreach (var item in XDocument.Load(xml).Descendants("item").Take(500))
        {
            var title = item.Element("title")?.Value.Trim();
            if (string.IsNullOrEmpty(title) || title.Length > 350 ||
                !Uri.TryCreate(item.Element("link")?.Value.Trim(), UriKind.Absolute, out var link) ||
                link.Scheme != Uri.UriSchemeHttps || link.Host != (feed.ArticleHost ?? feed.Url.Host) ||
                !link.IsDefaultPort || link.UserInfo.Length != 0 ||
                !DateTimeOffset.TryParse(item.Element("pubDate")?.Value, CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal, out var published)) continue;

            result.Add(new(link, title, DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(published, oslo).Date), feed.ExactOnly));
        }
        return result;
    }
}
