using Adrians.Services;
using Microsoft.AspNetCore.Mvc;

namespace Adrians.Controllers;

public sealed class DigiController(DigiNewsService newsService) : Controller
{
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        return View(await newsService.GetNewsAsync(cancellationToken));
    }
}
