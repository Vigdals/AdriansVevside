namespace Adrians.Models;

public sealed record WowNewsArticle(
    string Title, string Description, string Url,
    IReadOnlyList<string> Categories, DateTimeOffset? PublishedAt,
    string SourceKey, string SourceName, bool IsForever);

public sealed record WowNewsSource(
    string Key, string Name, string FeedUrl, bool BlueTracker = false);

public sealed record WowNewsFeed(
    WowNewsSource Source, IReadOnlyList<WowNewsArticle> Articles,
    DateTimeOffset? LoadedAt, bool Available);

public sealed record WowNewsResource(string Name, string Url, string Description,
    IReadOnlyList<string> Categories);

public sealed record WowNewsDigestItem(WowNewsArticle Article, string Topic, string Excerpt);
