namespace Adrians.Services;

// A small extractive digest: no external AI, invented facts, or additional network requests.
public static class WowNewsDigestService
{
    private static readonly string[] PriorityTopics =
        ["Hotfixes", "Raiding", "PvP", "Paladin", "Blue Posts", "Economy"];

    public static IReadOnlyList<WowNewsDigestItem> Create(
        IEnumerable<WowNewsArticle> articles, DateTimeOffset now)
    {
        var recent = articles
            .Where(article => article.IsForever &&
                article.PublishedAt is { } published &&
                published >= now.AddDays(-7) && published <= now)
            .OrderByDescending(article => article.PublishedAt)
            .ToArray();

        // Give the last 24 hours precedence; within that window prioritise
        // hotfixes and gameplay updates, with at most one item per topic first.
        var ranked = recent
            .OrderByDescending(article => article.PublishedAt >= now.AddDays(-1))
            .ThenBy(TopicRank)
            .ThenByDescending(article => article.PublishedAt)
            .Select(article => new WowNewsDigestItem(article,
                PriorityTopics.FirstOrDefault(topic =>
                    article.Categories.Contains(topic, StringComparer.OrdinalIgnoreCase)) ?? "Nyheiter",
                Excerpt(article)))
            .ToArray();

        var diverse = ranked.DistinctBy(item => item.Topic, StringComparer.OrdinalIgnoreCase);
        return ranked.Where(item => item.Article.PublishedAt >= now.AddDays(-1))
            .DistinctBy(item => item.Topic, StringComparer.OrdinalIgnoreCase)
            .Concat(ranked.Where(item => item.Article.PublishedAt >= now.AddDays(-1)))
            .Concat(diverse).Concat(ranked)
            .DistinctBy(item => item.Article.Url, StringComparer.OrdinalIgnoreCase)
            .Take(5)
            .ToArray();
    }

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
