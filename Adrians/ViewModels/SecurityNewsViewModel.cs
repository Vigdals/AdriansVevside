using Adrians.Models;

namespace Adrians.ViewModels;

public sealed record SecurityNewsViewModel(
    IReadOnlyList<SecurityArticle> Articles,
    IReadOnlyList<SecuritySourceStatus> Sources,
    DateTimeOffset LoadedAt,
    IReadOnlyList<SecurityNewsHighlight> Digest);

public sealed record SecurityNewsHighlight(SecurityArticle Article, string Topic, string Excerpt);
