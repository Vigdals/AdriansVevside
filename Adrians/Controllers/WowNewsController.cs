using Adrians.Services;
using Adrians.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace Adrians.Controllers;

public sealed class WowNewsController(WowNewsService newsService) : Controller
{
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Index(
        string? q, string? category, int days, CancellationToken cancellationToken)
    {
        var feed = await newsService.GetNewsAsync(cancellationToken);
        q = q?.Trim() ?? string.Empty;
        category = category?.Trim() ?? string.Empty;
        if (q.Length > 200) q = q[..200];
        if (days is not (1 or 7 or 30)) days = 0;

        var categories = feed.Articles.SelectMany(article => article.Categories)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(value => value, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        category = categories.FirstOrDefault(value =>
            value.Equals(category, StringComparison.OrdinalIgnoreCase)) ?? string.Empty;

        var cutoff = DateTimeOffset.UtcNow.AddDays(-days);
        var articles = feed.Articles.Where(article =>
            (q.Length == 0 ||
                article.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                article.Description.Contains(q, StringComparison.OrdinalIgnoreCase)) &&
            (category.Length == 0 ||
                article.Categories.Contains(category, StringComparer.OrdinalIgnoreCase)) &&
            (days == 0 || article.PublishedAt >= cutoff)).ToArray();

        return View(new WowNewsViewModel(articles, categories, q, category, days,
            feed.Articles.Count, feed.LoadedAt, feed.Available));
    }
}
