using System.Globalization;
using System.Text;
using System.Text.Json;
using Adrians.ViewModels;

namespace Adrians.Services;

// One shared snapshot for the menu, dashboard and ski pages. No HTTP on page loads.
public sealed class HeggmyraneService(
    IHttpClientFactory clients, ILogger<HeggmyraneService> logger) : BackgroundService
{
    public const string LocationUrl = "https://www.loyper.net/location/sognskisenter";
    private volatile SporetStatusViewModel snapshot = Status(null, null);

    public SporetStatusViewModel Current => snapshot;

    private static SporetStatusViewModel Status(DateTimeOffset? prepared, DateTimeOffset? checkedAt) =>
        new("Heggmyrane", [new SporetRouteStatus("Sogn Skisenter", prepared)], checkedAt, checkedAt is null)
        {
            SourceName = "Løyper.net",
            SourceUrl = LocationUrl
        };

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(5));
        do
        {
            try
            {
                using var client = clients.CreateClient("loyper");
                var html = await client.GetStringAsync(LocationUrl, stoppingToken);
                var now = DateTimeOffset.UtcNow;
                snapshot = Status(ReadPrepared(html, now), now);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested &&
                ex is HttpRequestException or OperationCanceledException or JsonException or FormatException)
            {
                snapshot = snapshot with { IsStale = true };
                logger.LogWarning(ex, "Klarte ikkje oppdatere preppestatus for Heggmyrane");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    // The public page embeds the location as a JSON object inside a Next.js string.
    // Other ski areas in the same HTML have their own last_update values.
    internal static DateTimeOffset? ReadPrepared(string html, DateTimeOffset now)
    {
        const string prefix = "self.__next_f.push([1,";
        const string marker = "\"location\":{\"id\":\"sognskisenter\"";
        foreach (var part in html.Split(prefix).Skip(1))
        {
            var end = part.IndexOf("])</script>", StringComparison.Ordinal);
            if (end < 0 || !part[..end].Contains("sognskisenter", StringComparison.Ordinal))
                continue;

            var payload = JsonSerializer.Deserialize<string>(part.AsSpan(0, end));
            if (payload is null) continue;
            var index = payload.IndexOf(marker, StringComparison.Ordinal);
            if (index < 0) continue;

            var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(payload[(index + "\"location\":".Length)..]));
            using var location = JsonDocument.ParseValue(ref reader);
            if (!location.RootElement.TryGetProperty("last_update", out var field)) break;
            if (field.ValueKind == JsonValueKind.Null) return null;
            if (field.ValueKind == JsonValueKind.String && field.GetString() is string value &&
                value.StartsWith("$D", StringComparison.Ordinal) && value.EndsWith('Z') &&
                DateTimeOffset.TryParse(value.AsSpan(2), CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal, out var time) &&
                time > DateTimeOffset.UnixEpoch && time <= now.AddMinutes(5))
                return time;

            break;
        }
        throw new FormatException("Manglar gyldig prepareringstid for Sogn Skisenter.");
    }
}
