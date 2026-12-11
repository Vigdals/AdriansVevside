namespace Adrians.Services;

// A small extractive digest: no external AI, invented facts, or additional network requests.
public static class WowNewsDigestService
{
    private static readonly string[] PriorityTopics =
        ["Hotfixes", "Raiding", "PvP", "Paladin", "Blue Posts", "Economy"];

    public static IReadOnlyList<WowNewsDigestItem> Create(
        IEnumerable<WowNewsArticle> articles, DateTimeOffset now)
    {
        var lastDay = now.AddDays(-1);
        var ranked = articles
            .Where(article => article.IsForever &&
                article.PublishedAt is { } published &&
                published >= now.AddDays(-7) && published <= now)
            .Select(article => (Article: article, MarketUpdate: article.PublishedAt >= lastDay && IsMarketUpdate(article)))
            .OrderByDescending(item => item.Article.PublishedAt >= lastDay)
            .ThenByDescending(item => item.MarketUpdate)
            .ThenBy(item => item.MarketUpdate ? 0 : TopicRank(item.Article))
            .ThenByDescending(item => item.Article.PublishedAt)
            .Select(item => new WowNewsDigestItem(item.Article,
                item.MarketUpdate ? "Economy" :
                    PriorityTopics.ElementAtOrDefault(TopicRank(item.Article)) ?? "Nyheiter",
                Excerpt(item.Article)))
            .ToArray();

        var latest = ranked.Where(item => item.Article.PublishedAt >= lastDay);
        var diverse = ranked.DistinctBy(item => item.Topic, StringComparer.OrdinalIgnoreCase);
        return latest.DistinctBy(item => item.Topic, StringComparer.OrdinalIgnoreCase)
            .Concat(latest)
            .Concat(diverse).Concat(ranked)
            .DistinctBy(item => item.Article.Url, StringComparer.OrdinalIgnoreCase)
            .Take(5)
            .ToArray();
    }

    private static bool IsMarketUpdate(WowNewsArticle article) =>
        WowNewsService.Matches(article.Title,
            @"\b(consumables?|consumes|elixirs?|flasks?|potions?|herbs?|auction house|crafting|recipes?)\b") &&
        WowNewsService.Matches(article.Title,
            @"\b(costs?|cheaper|prices?|durations?|reduc\w*|increas\w*|adjust\w*|chang\w*|now live)\b");

    private static int TopicRank(WowNewsArticle article)
    {
        var index = Array.FindIndex(PriorityTopics, topic =>
            article.Categories.Contains(topic, StringComparer.OrdinalIgnoreCase));
        return index < 0 ? PriorityTopics.Length : index;
    }

    private static string Excerpt(WowNewsArticle article)
    {
        var description = article.Description.Trim();
        if (description.Equals(article.Title, StringComparison.OrdinalIgnoreCase))
            return string.Empty;

        const int maxLength = 180;
        if (description.Length <= maxLength) return description;
        var end = description.LastIndexOf(' ', maxLength);
        return description[..(end > 0 ? end : maxLength)].TrimEnd() + "…";
    }
}
