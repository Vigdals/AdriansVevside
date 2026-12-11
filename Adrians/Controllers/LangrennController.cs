using Adrians.Services;
using Adrians.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace Adrians.Controllers;

public class LangrennController(
    MeteorologiskInstituttKorttidsvarselService weather,
    FrostService frost,
    ILogger<LangrennController> logger) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var snowTask = Task.WhenAll(
            LoadSnowAsync("Mjølversgrendi", "SN55430:0", ct),
            LoadSnowAsync("Hafslo", "SN55550:0", ct),
            LoadSnowAsync("Hodlekve", "SN55740:0", ct));

        var weatherTask = Task.WhenAll(
            LoadWeatherAsync("Brunestegen", 61.41811, 7.29553, ct),
            LoadWeatherAsync("Heggmyrane", 61.335538222693714, 7.21928243332502, ct),
            LoadWeatherAsync("Hodlekve", 61.2850818, 6.9782066, ct));

        await Task.WhenAll(snowTask, weatherTask);
        return View(new SkiOverviewViewModel(await snowTask, await weatherTask));
    }

    public Task<IActionResult> Heggis(CancellationToken ct) =>
        SkiAreaAsync("Heggis", "Heggmyrane", 61.335538222693714, 7.21928243332502,
            "Hafslo", "SN55550:0", ct);

    public Task<IActionResult> Hodlekve(CancellationToken ct) =>
        SkiAreaAsync("Hodlekve", "Hodlekve", 61.2850818, 6.9782066,
            "Hodlekve", "SN55740:0", ct);

    public async Task<IActionResult> Brunestegen(CancellationToken ct)
    {
        var forecast = await LoadWeatherAsync("Brunestegen", 61.41811, 7.29553, ct);
        return View(new SkiAreaViewModel(forecast, null));
    }

    private async Task<IActionResult> SkiAreaAsync(string view, string location, double lat, double lon,
        string snowLocation, string station, CancellationToken ct)
    {
        var weatherTask = LoadWeatherAsync(location, lat, lon, ct);
        var snowTask = LoadSnowAsync(snowLocation, station, ct);
        await Task.WhenAll(weatherTask, snowTask);
        return View(view, new SkiAreaViewModel(await weatherTask, await snowTask));
    }

    private async Task<KorttidsvarselViewModel?> LoadWeatherAsync(string location, double lat, double lon, CancellationToken ct)
    {
        try
        {
            return await weather.HentKorttidsvarselAsync(location, lat, lon, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Klarte ikkje hente vêr for {Location}", location);
            return null;
        }
    }

    private async Task<FrostSnowDepth?> LoadSnowAsync(string location, string station, CancellationToken ct)
    {
        try
        {
            return await frost.GetCurrentSnowDepthAsync(location, station, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Klarte ikkje hente snømengd for {Location}", location);
            return null;
        }
    }
}
