namespace Adrians.Models;

public sealed record NorwegianIncident(DateOnly Date, string Title, string Sector,
    string AttackType, string Summary, string Caveat, IReadOnlyList<Uri> Sources)
{
    public IReadOnlyList<IncidentLink> Coverage { get; init; } = [];
}

public sealed record IncidentLink(Uri Url, string Label, bool Related);

public sealed record IncidentSnapshot(IReadOnlyList<NorwegianIncident> Entries, DateTimeOffset RetrievedAt)
{
    public IReadOnlyList<string> Unavailable { get; init; } = [];
}
