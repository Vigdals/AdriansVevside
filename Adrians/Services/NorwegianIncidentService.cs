using System.Globalization;
using System.Text;
using Microsoft.VisualBasic.FileIO;

namespace Adrians.Services;

public sealed class NorwegianIncidentService(IHttpClientFactory clients, ILogger<NorwegianIncidentService> logger)
{
    public const string Source = "https://fmcybersecurity.com/innsikt/dataangrep/norge/";
    private const string Csv = "https://fmcybersecurity.com/data/attacks/c-no-nb.csv";
    private readonly SemaphoreSlim gate = new(1, 1);
    private IncidentSnapshot? current;
    private DateTimeOffset nextCheck;

    public async Task<IncidentSnapshot?> GetAsync(CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try
        {
            if (DateTimeOffset.UtcNow < nextCheck) return current;

            using var client = clients.CreateClient("fm-incidents");
            var bytes = await client.GetByteArrayAsync(Csv, ct);
            var entries = Parse(bytes);
            current = new IncidentSnapshot(entries, DateTimeOffset.UtcNow);
            nextCheck = current.RetrievedAt.AddMinutes(15);
            return current;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested &&
            ex is HttpRequestException or OperationCanceledException or InvalidDataException
                or MalformedLineException or DecoderFallbackException)
        {
            logger.LogWarning(ex, "Kunne ikkje hente eller lese norske dataangrep frå FM CyberSecurity");
            current = null;
            nextCheck = DateTimeOffset.UtcNow.AddMinutes(1);
            return null;
        }
        finally
        {
            gate.Release();
        }
    }

    internal static IReadOnlyList<NorwegianIncident> Parse(byte[] bytes)
    {
        using var parser = new TextFieldParser(new MemoryStream(bytes), new UTF8Encoding(false, true), true);
        parser.SetDelimiters(",");
        parser.HasFieldsEnclosedInQuotes = true;
        var header = parser.ReadFields() ?? throw new InvalidDataException("Tom CSV");
        int Column(string name)
        {
            var index = Array.IndexOf(header, name);
            return index >= 0 ? index : throw new InvalidDataException($"Manglar feltet {name}");
        }

        int date = Column("dato"), id = Column("id"), title = Column("tittel"), country = Column("land"),
            tags = Column("stikkord"), summary = Column("sammendrag"), caveat = Column("forbehold"),
            urls = Column("kildelenker");
        var rows = new List<NorwegianIncident>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        while (parser.ReadFields() is { } row)
        {
            if (row.Length != header.Length || row[id].Length == 0 || row[title].Length == 0 ||
                !DateOnly.TryParseExact(row[date], "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var day))
                throw new InvalidDataException("Ugyldig hendingsrad");
            if (row[country] != "NO" || !ids.Add(row[id])) continue;

            var parts = row[tags].Split(';', StringSplitOptions.TrimEntries);
            if (parts.Length != 3) throw new InvalidDataException("Uventa format på stikkord");
            var sources = new List<Uri>();
            foreach (var link in row[urls].Split(' ', StringSplitOptions.RemoveEmptyEntries))
                if (Uri.TryCreate(link, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps)
                    sources.Add(uri);

            rows.Add(new(day, row[title], parts[1], parts[2], row[summary], row[caveat], sources));
        }
        if (rows.Count == 0) throw new InvalidDataException("Ingen norske hendingar");
        return rows.OrderByDescending(x => x.Date).ToArray();
    }
}
