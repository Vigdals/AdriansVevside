namespace Adrians.ViewModels;

public sealed record WowNewsViewModel(
    IReadOnlyList<WowNewsArticle> Articles,
    IReadOnlyList<string> Categories,
    string Query,
    string Category,
    int Days,
    int TotalCount,
    DateTimeOffset? LoadedAt,
    bool Available);
