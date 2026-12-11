namespace Adrians.Models;

public sealed record DigiArticle(
    string Title,
    string Description,
    string Url,
    string SourceKey,
    string SourceName,
    string Category,
    DateTimeOffset? PublishedAt);

public sealed record DigiSourceStatus(
    string Key,
    string Name,
    string Category,
    string FeedUrl,
    int ArticleCount,
    bool Available);
