namespace Adrians.ViewModels;

public sealed record SkiOverviewViewModel(
    IReadOnlyList<FrostSnowDepth?> SnowStations,
    IReadOnlyList<KorttidsvarselViewModel?> Forecasts);

public sealed record SkiAreaViewModel(KorttidsvarselViewModel? Forecast, FrostSnowDepth? Snow);
