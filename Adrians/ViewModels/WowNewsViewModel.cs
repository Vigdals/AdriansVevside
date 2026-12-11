namespace Adrians.ViewModels;

public sealed record WowNewsViewModel(
    IReadOnlyList<WowNewsArticle> Articles,
    IReadOnlyList<WowNewsFeed> Sources,
    IReadOnlyList<WowNewsResource> Resources,
    IReadOnlyList<string> Categories,
    string Query, string Category, string Source, string Scope, int Days, int TotalCount,
    IReadOnlyList<WowNewsDigestItem> Digest);
