namespace Adrians.ViewModels;

public sealed class PiDashboardViewModel
{
    public required string Stadnamn { get; init; }
    public required DateTimeOffset SistOppdatert { get; init; }
    public KorttidsvarselViewModel? Korttidsvarsel { get; init; }
    public TommekalenderViewModel? Tommekalender { get; init; }
}
