namespace Adrians.Models;

public sealed record SecurityArticle(
    string Title,
    string Description,
    string Url,
    string SourceKey,
    string SourceName,
    string Category,
    DateTimeOffset? PublishedAt);

public sealed record SecuritySourceStatus(
    string Key,
    string Name,
    string Category,
    string FeedUrl,
    int ArticleCount,
    bool Available);
