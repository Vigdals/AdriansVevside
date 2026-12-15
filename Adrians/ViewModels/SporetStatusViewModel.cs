namespace Adrians.ViewModels;

public sealed record SporetRouteStatus(string Name, DateTimeOffset? LastPrepared);

public sealed record SporetStatusViewModel(
    string Name,
    IReadOnlyList<SporetRouteStatus> Routes,
    DateTimeOffset? LastChecked,
    bool IsStale)
{
    public string SourceName { get; init; } = "Sporet";
    public string SourceUrl { get; init; } = "https://sporet.no/";
}
