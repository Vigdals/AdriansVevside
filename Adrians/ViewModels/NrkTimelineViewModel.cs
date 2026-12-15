namespace Adrians.ViewModels;

public sealed record NrkTimelineViewModel(IReadOnlyList<SecurityArticle> Articles, bool Available);
