using System.Text.Json;
using Adrians.ViewModels;
using Adrians.Services;
using Microsoft.AspNetCore.Mvc;

namespace Adrians.ViewComponents;

public sealed class SporetStatusViewComponent : ViewComponent
{
    private readonly IConfiguration _configuration;

    private readonly HeggmyraneService _heggmyrane;

    public SporetStatusViewComponent(IConfiguration configuration, HeggmyraneService heggmyrane)
    {
        _configuration = configuration;
        _heggmyrane = heggmyrane;
    }

    public IViewComponentResult Invoke(string? area = null, bool menu = false)
    {
        // Share one snapshot between the page and its navigation.
        if (HttpContext.Items[typeof(SporetStatusViewComponent)] is not List<SporetStatusViewModel> areas)
        {
            areas = LoadAreas();
            HttpContext.Items[typeof(SporetStatusViewComponent)] = areas;
        }

        if (menu)
            return View("Menu", areas);

        return View(area is null ? areas : areas.Where(a => a.Name == area).ToList());
    }

    private List<SporetStatusViewModel> LoadAreas()
    {
        var areas = new List<SporetStatusViewModel>();

        {
            var routes = new Dictionary<int, SporetRouteStatus>
            {
                [10058] = new("Lysløypa Sogndal", null),
                [10059] = new("Sogndal øvre løype", null)
            };
            areas.Add(ReadArea("Hodlekve",
                _configuration["Sporet:StatusPath"] ?? "/app/sporet/status.json", routes));
        }

        {
            var routes = new Dictionary<int, SporetRouteStatus>
            {
                [10756] = new("Brunestegen", null)
            };
            areas.Add(ReadArea("Brunestegen",
                _configuration["Sporet:BrunestegenStatusPath"] ?? "/app/sporet/brunestegen.json", routes));
        }

        areas.Add(_heggmyrane.Current);
        return areas;
    }

    private static SporetStatusViewModel ReadArea(string name, string path, Dictionary<int, SporetRouteStatus> routes)
    {
        DateTimeOffset? checkedAt = null;
        var stale = true;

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

        return new SporetStatusViewModel(name, routes.Values.ToArray(), checkedAt, stale);
    }
}
