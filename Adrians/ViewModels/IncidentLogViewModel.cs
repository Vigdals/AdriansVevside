namespace Adrians.ViewModels;

public sealed record IncidentLogViewModel(IncidentSnapshot? Data, string? Sector, string? AttackType, string? Query)
{
    public static readonly TimeZoneInfo Oslo = TimeZoneInfo.FindSystemTimeZoneById("Europe/Oslo");
    public DateOnly Today { get; } = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, Oslo).Date);
    public IReadOnlyList<NorwegianIncident> Entries { get; } = Data?.Entries.Where(x =>
        (string.IsNullOrEmpty(Sector) || x.Sector == Sector) &&
        (string.IsNullOrEmpty(AttackType) || x.AttackType == AttackType) &&
        (string.IsNullOrEmpty(Query) || x.Title.Contains(Query, StringComparison.OrdinalIgnoreCase) ||
            x.Summary.Contains(Query, StringComparison.OrdinalIgnoreCase))).ToArray() ?? [];

    public int Since(DateOnly start) => Entries.Count(x => x.Date >= start && x.Date <= Today);

    public IEnumerable<(DateOnly Month, int Count)> Months()
    {
        var first = new DateOnly(Today.Year, Today.Month, 1);
        for (var i = -11; i <= 0; i++)
        {
            var month = first.AddMonths(i);
            yield return (month, Entries.Count(x => x.Date >= month && x.Date < month.AddMonths(1) && x.Date <= Today));
        }
    }
}
