using Adrians.Services;
using Adrians.ViewModels;
using Microsoft.AspNetCore.Mvc;
using System.Text.RegularExpressions;

namespace Adrians.Controllers;

public sealed class WowNewsController(WowNewsService newsService) : Controller
{
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Index(string? q, string? category, string? source,
        string? scope, int days, CancellationToken cancellationToken)
    {
        var feeds = await newsService.GetNewsAsync(cancellationToken);
        q = q?.Trim() ?? string.Empty;
        if (q.Length > 200) q = q[..200];
        if (days is not (1 or 7 or 30)) days = 0;
        scope = scope == "all" ? "all" : "forever";
        source = WowNewsCatalog.Sources.Any(item => item.Key == source) ? source! : string.Empty;

        var pool = feeds.SelectMany(feed => feed.Articles)
            .Where(article => scope == "all" || article.IsForever).ToArray();
        var categories = WowNewsCatalog.Topics.Concat(pool.SelectMany(article => article.Categories))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        category = categories.FirstOrDefault(value =>
            value.Equals(category, StringComparison.OrdinalIgnoreCase)) ?? string.Empty;

        var now = DateTimeOffset.UtcNow;
        var cutoff = now.AddDays(-days);
        var filtered = pool.Where(article =>
            (source.Length == 0 || article.SourceKey == source) &&
            (q.Length == 0 ||
                article.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                article.Description.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                article.SourceName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                article.Categories.Any(value => value.Contains(q, StringComparison.OrdinalIgnoreCase))) &&
            (category.Length == 0 || article.Categories.Contains(category, StringComparer.OrdinalIgnoreCase)) &&
            (days == 0 || article.PublishedAt >= cutoff));

        var articles = Deduplicate(filtered).Take(180).ToArray();
        var latestForever = Deduplicate(feeds.SelectMany(feed => feed.Articles)
            .Where(article => article.IsForever));
        var digest = WowNewsDigestService.Create(latestForever, now);
        var resources = WowNewsCatalog.Resources
            .Where(item => category.Length == 0 ||
                item.Categories.Contains(category, StringComparer.OrdinalIgnoreCase)).ToArray();
        return View(new WowNewsViewModel(articles, feeds, resources, categories, q, category,
            source, scope, days, Deduplicate(pool).Count(), digest));
    }

    private static IEnumerable<WowNewsArticle> Deduplicate(IEnumerable<WowNewsArticle> articles) =>
        articles.OrderByDescending(article => article.PublishedAt)
            .DistinctBy(article => new Uri(article.Url).GetLeftPart(UriPartial.Query).TrimEnd('/'),
                StringComparer.OrdinalIgnoreCase)
            .DistinctBy(article => Regex.Replace(article.Title.ToLowerInvariant(), @"[^\p{L}\p{N}]+", " ").Trim(),
                StringComparer.OrdinalIgnoreCase);
}
