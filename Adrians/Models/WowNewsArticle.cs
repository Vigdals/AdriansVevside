namespace Adrians.Models;

public sealed record WowNewsArticle(
    string Title,
    string Description,
    string Url,
    IReadOnlyList<string> Categories,
    DateTimeOffset? PublishedAt);

public sealed record WowNewsFeed(
    IReadOnlyList<WowNewsArticle> Articles,
    DateTimeOffset? LoadedAt,
    bool Available);
