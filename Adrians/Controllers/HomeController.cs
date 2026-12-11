using System.Diagnostics;
using Adrians.Models;
using Adrians.Services;
using Adrians.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace Adrians.Controllers;

public sealed class HomeController : Controller
{
    private const string Stadnamn = "Sogndal";

    private const double SogndalLat = 61.22908;

    private const double SogndalLon = 7.09674;

    private static readonly IReadOnlyList<DashboardCountdownViewModel>
        DashboardCountdowns =
        [
            new()
            {
                Id = "CountdownSTR",
                Tittel = "Sognefjord Trail Run",
                Undertittel = "",
                Tidspunkt =
                    new DateTimeOffset(
                        2027,
                        8,
                        28,
                        6,
                        0,
                        0,
                        TimeSpan.FromHours(2)),
                BildeUrl = "/img/STR.png",
                AltTekst = "Sognefjord Trail Run"
            },
            new()
            {
                Id = "CountdownLFI",
                Tittel = "Lustrafjorden Inn",
                Undertittel = "",
                Tidspunkt =
                    new DateTimeOffset(
                        2026,
                        8,
                        15,
                        8,
                        0,
                        0,
                        TimeSpan.FromHours(2)),
                BildeUrl = "/img/lustrafjorden_inn.png",
                AltTekst = "Lustrafjorden Inn"
            }
        ];

    private static readonly IReadOnlyList<DashboardLinkViewModel>
        DashboardLinks =
        [
            new()
            {
                Tittel = "Hacker News",
                Url = "/HackerNews",
                Tekst = "Nerdepåfyll"
            },
            new()
            {
                Tittel = "Barça",
                Url = "/Barca",
                Tekst = "Fotball"
            },
            new()
            {
                Tittel = "FPL",
                Url = "/FPL",
                Tekst = "Fantasy"
            }
        ];

    private readonly ILogger<HomeController> _logger;
    private readonly MeteorologiskInstituttKorttidsvarselService
        _korttidsvarsel;
    private readonly NifsKampService _nifsKampService;
    private readonly PublicPiStatusService _piStatusService;
    private readonly SimasTommekalenderService _tommekalenderService;
    private readonly UptimeKumaService _uptimeKumaService;

    public HomeController(
        ILogger<HomeController> logger,
        MeteorologiskInstituttKorttidsvarselService korttidsvarsel,
        NifsKampService nifsKampService,
        PublicPiStatusService piStatusService,
        SimasTommekalenderService tommekalenderService,
        UptimeKumaService uptimeKumaService)
    {
        _logger = logger;

        _korttidsvarsel = korttidsvarsel;

        _nifsKampService = nifsKampService;

        _piStatusService = piStatusService;

        _tommekalenderService = tommekalenderService;

        _uptimeKumaService = uptimeKumaService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        CancellationToken cancellationToken)
    {
        var model =
            await BuildPublicDashboardAsync(
                cancellationToken);

        return View(model);
    }

    [HttpGet]
    [ResponseCache(
        Duration = 0,
        Location = ResponseCacheLocation.None,
        NoStore = true)]
    public async Task<IActionResult> Pi(
        CancellationToken cancellationToken)
    {
        var weatherTask = LoadWeatherAsync(cancellationToken);
        var wasteTask = LoadWasteAsync(cancellationToken);
        await Task.WhenAll(weatherTask, wasteTask);

        return View(new PiDashboardViewModel
        {
            Stadnamn = Stadnamn,
            SistOppdatert = DateTimeOffset.Now,
            Korttidsvarsel = await weatherTask,
            Tommekalender = await wasteTask
        });
    }

    private Task<KorttidsvarselViewModel?> LoadWeatherAsync(CancellationToken cancellationToken)
    {
        return TryLoadAsync(
            ct => _korttidsvarsel.HentKorttidsvarselAsync(Stadnamn, SogndalLat, SogndalLon, ct),
            "Klarte ikkje hente korttidsvarsel.", cancellationToken);
    }

    private Task<TommekalenderViewModel?> LoadWasteAsync(CancellationToken cancellationToken)
    {
        return TryLoadAsync(
            ct => _tommekalenderService.HentTommekalenderAsync(ct),
            "Klarte ikkje hente tømmekalender.", cancellationToken,
            new TommekalenderViewModel
            {
                Adresse = "Leitevegen 15",
                Feilmelding = "Tømmekalender kunne ikkje hentast akkurat no."
            });
    }

    private async Task<PublicDashboardViewModel> BuildPublicDashboardAsync(CancellationToken cancellationToken)
    {
        var weatherTask = LoadWeatherAsync(cancellationToken);
        var wasteTask = LoadWasteAsync(cancellationToken);
        var sogndalTask = TryLoadAsync(_ => _nifsKampService.HentNesteSogndalKampAsync(),
            "Klarte ikkje hente neste Sogndal-kamp.", cancellationToken);
        var barcelonaTask = TryLoadAsync(_ => _nifsKampService.HentNesteBarcelonaKampAsync(),
            "Klarte ikkje hente neste Barcelona-kamp.", cancellationToken);
        var piTask = TryLoadAsync(ct => _piStatusService.GetStatusAsync(ct),
            "Klarte ikkje hente public Pi-status.", cancellationToken,
            new PublicPiStatus { Status = "unknown", Message = "Pi-status kunne ikkje hentast akkurat no." });
        var uptimeTask = TryLoadAsync(ct => _uptimeKumaService.GetStatusAsync(ct),
            "Klarte ikkje hente status frå Uptime Kuma.", cancellationToken);

        await Task.WhenAll(weatherTask, wasteTask, sogndalTask, barcelonaTask, piTask, uptimeTask);

        return new PublicDashboardViewModel
        {
            Stadnamn = Stadnamn,
            Korttidsvarsel = await weatherTask,
            Tommekalender = await wasteTask,
            NesteSogndalKamp = await sogndalTask,
            NesteBarcelonaKamp = await barcelonaTask,
            PiStatus = await piTask,
            UptimeKumaStatus = await uptimeTask,
            SistOppdatert = DateTimeOffset.Now,
            Countdowns = DashboardCountdowns,
            Links = DashboardLinks
        };
    }

    private async Task<T?> TryLoadAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        string errorMessage,
        CancellationToken cancellationToken,
        T? fallback = default)
    {
        try
        {
            return await operation(
                cancellationToken);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "{ErrorMessage}",
                errorMessage);

            return fallback;
        }
    }

    [ResponseCache(
        Duration = 0,
        Location = ResponseCacheLocation.None,
        NoStore = true)]
    public IActionResult Error()
    {
        return View(
            new ErrorViewModel
            {
                RequestId =
                    Activity.Current?.Id ??
                    HttpContext.TraceIdentifier
            });
    }
}