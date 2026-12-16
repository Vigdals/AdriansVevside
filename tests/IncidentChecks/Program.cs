global using Adrians.Models;
global using Microsoft.Extensions.Logging;
using Adrians.Services;
using System.Text;

static void Check(bool ok, string name)
{
    if (!ok) throw new InvalidOperationException(name);
    Console.WriteLine($"OK: {name}");
}

var csv = """
dato,id,tittel,land,stikkord,sammendrag,forbehold,kildelenker
2026-11-21,A,Fjordvik,NO,Norge; Kommune; DDoS,"Test, med komma",,https://www.digi.no/gamal/1234567 https://example.org/post?utm_source=a
2026-11-21,a,Fjordvik,NO,Norge; Kommune; DDoS,Test,,https://digi.no/ny/1234567 https://example.org/post/#top https://example.org/b
2026-11-23,B,Fjordvik,NO,Norge; Kommune; DDoS,Test,,https://example.org/b
2026-11-21,C,Nordvik,NO,Norge; Kommune; DDoS,Test,,https://example.org/b
""";
var rows = NorwegianIncidentService.Parse(Encoding.UTF8.GetBytes(csv));
Check(rows.Count == 3, "Same ID blir éi rad, delt kjelde eller same namn slår ikkje saman andre hendingar");
var day = new DateOnly(2026, 11, 21);
IncidentReport Report(string path, string title, int days = 0, bool exact = false) =>
    new(new Uri("https://www.digi.no/" + path), title, day.AddDays(days), exact);
IncidentReport[] reports =
[
    Report("endra/1234567", "Dataangrep i Fjordvik"),
    Report("fleire", "Dataangrep i Fjordvik", 1),
    Report("drift", "DDoS i Nordvik", exact: true),
    Report("ny", "Nordvik melder om dataangrep", 2),
    Report("anna", "Dataangrep i Nordvika"),
    Report("gamal", "Dataangrep i Nordvik", 9),
    Report("drift2", "Vedlikehald i Nordvik")
];
var result = IncidentMatcher.Combine(rows, reports.Concat(reports));
var first = result.Single(r => r.Title == "Fjordvik" && r.Date == day);
Check(first.Coverage.Count == 3 && first.Coverage.Count(x => x.Label == reports[0].Title) == 1,
    "Endra slug, www, sporing og fragment gir ikkje ekstra lenkjer");
Check(!result.Where(r => r.Title == "Fjordvik").SelectMany(r => r.Coverage).Any(x => x.Related),
    "Tvetydige saker blir ikkje kopla");
Check(result.Count == 3 && result.Single(r => r.Title == "Nordvik").Coverage.Single(x => x.Related).Url == reports[3].Url,
    "Berre éi relevant oppfølging, ingen nye hendingar ved dobbel innlesing");
Check(IncidentMatcher.Key(new("https://nrk.no/nyheter/1.12345678")) ==
    IncidentMatcher.Key(new("https://www.nrk.no/artikkel/test-1.12345678")), "Same NRK-ID");
Check(IncidentMatcher.Key(new("https://example.org/?id=1")) != IncidentMatcher.Key(new("https://example.org/?id=2")),
    "Ulike artikkelparametrar blir bevarte");
Check(IncidentFeeds.Parse(IncidentFeeds.Sources[0], Encoding.UTF8.GetBytes(
    "<rss><item><title>Test</title><pubDate>Wed, 02 Dec 2026 16:27:47 GMT</pubDate><link>https://example.org/</link></item></rss>")).Count == 0,
    "Digdir-lenkjer må peike til rett vert");

var factory = new FakeClients(csv);
var service = new NorwegianIncidentService(factory,
    Microsoft.Extensions.Logging.Abstractions.NullLogger<NorwegianIncidentService>.Instance);
var snapshots = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => service.GetAsync(default)));
Check(snapshots.All(x => x is { Entries.Count: 3 } && x.Unavailable.SequenceEqual(["Digdir"])),
    "Manglande Digdir-feed påverkar ikkje FM-tala");
Check(factory.Handler.Calls == 4, "Fem samtidige lesarar gir berre éi henting per kjelde");

sealed class FakeClients(string csv) : IHttpClientFactory
{
    public FakeHandler Handler { get; } = new(csv);
    public HttpClient CreateClient(string name) => new(Handler, disposeHandler: false);
}

sealed class FakeHandler(string csv) : HttpMessageHandler
{
    public int Calls;
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        Interlocked.Increment(ref Calls);
        await Task.Delay(10, ct);
        var host = request.RequestUri!.Host;
        if (host == "status.digdir.no") throw new HttpRequestException("Simulert kjeldefeil");
        var body = host == "fmcybersecurity.com" ? csv :
            $"<rss><item><title>Test</title><link>https://{host}/test</link><pubDate>Wed, 02 Dec 2026 16:27:47 GMT</pubDate></item></rss>";
        return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent(body) };
    }
}