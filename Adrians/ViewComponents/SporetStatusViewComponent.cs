using System.Text.Json;
using Adrians.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace Adrians.ViewComponents;

public sealed class SporetStatusViewComponent : ViewComponent
{
    private readonly IConfiguration _configuration;

    public SporetStatusViewComponent(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public IViewComponentResult Invoke()
    {
        var routes = new Dictionary<int, SporetRouteStatus>
        {
            [10058] = new("Lysløypa Sogndal", null),
            [10059] = new("Sogndal øvre løype", null)
        };
        DateTimeOffset? checkedAt = null;
        var stale = true;
        var path = _configuration["Sporet:StatusPath"] ?? "/app/sporet/status.json";

        try
        {
            using var stream = System.IO.File.OpenRead(path);
            using var document = JsonDocument.Parse(stream);
            var root = document.RootElement;
            if (root.TryGetProperty("segment", out var segments) &&
                segments.ValueKind == JsonValueKind.Object)
            {
                foreach (var segment in segments.EnumerateObject())
                {
                    var keys = segment.Name.Split('/');
                    if (keys.Length != 2 ||
                        !int.TryParse(keys[0], out var routeId) ||
                        !routes.TryGetValue(routeId, out var route) ||
                        segment.Value.ValueKind != JsonValueKind.Number ||
                        !segment.Value.TryGetDouble(out var seconds) ||
                        !double.IsFinite(seconds) ||
                        seconds < 0 || seconds > DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeSeconds())
                    {
                        continue;
                    }

                    var prepared = DateTimeOffset.UnixEpoch.AddSeconds(seconds);
                    if (route.LastPrepared is null || prepared > route.LastPrepared.Value)
                    {
                        routes[routeId] = route with { LastPrepared = prepared };
                    }
                }

                checkedAt = System.IO.File.GetLastWriteTimeUtc(path);
                stale = DateTimeOffset.UtcNow - checkedAt.Value > TimeSpan.FromMinutes(15) ||
                    (root.TryGetProperty("avvist", out var rejected) &&
                     rejected.ValueKind == JsonValueKind.True);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            // The dashboard remains available when the local notifier is unavailable.
        }

        return View(new SporetStatusViewModel(routes.Values.ToArray(), checkedAt, stale));
    }
}
