namespace Adrians.Models;

public sealed record NorwegianIncident(DateOnly Date, string Title, string Sector,
    string AttackType, string Summary, string Caveat, IReadOnlyList<Uri> Sources);

public sealed record IncidentSnapshot(IReadOnlyList<NorwegianIncident> Entries, DateTimeOffset RetrievedAt);
