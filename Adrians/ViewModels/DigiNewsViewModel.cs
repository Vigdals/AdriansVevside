using Adrians.Models;

namespace Adrians.ViewModels;

public sealed record DigiNewsViewModel(
    IReadOnlyList<DigiArticle> Articles,
    IReadOnlyList<DigiSourceStatus> Sources,
    DateTimeOffset LoadedAt);
