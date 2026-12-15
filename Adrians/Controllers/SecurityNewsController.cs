using Adrians.Services;
using Microsoft.AspNetCore.Mvc;

namespace Adrians.Controllers;

public sealed class SecurityNewsController(SecurityNewsService newsService) : Controller
{
    [HttpGet("/digi")]
    [HttpGet("/digi/index")]
    public IActionResult Legacy() =>
        LocalRedirectPermanent("~/it-sec" + Request.QueryString.Value);

    [HttpGet("/it-sec")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        return View(await newsService.GetNewsAsync(cancellationToken));
    }

    [HttpGet("/it-sec/dataangrep")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Dataangrep(
        [FromServices] NorwegianIncidentService incidents,
        string? sector, string? type, string? q, CancellationToken cancellationToken)
    {
        var data = await incidents.GetAsync(cancellationToken);
        return View(new Adrians.ViewModels.IncidentLogViewModel(data, sector, type, q?.Trim()));
    }
}
