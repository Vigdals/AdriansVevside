namespace Adrians.ViewModels;

public sealed record SkiOverviewViewModel(
    IReadOnlyList<FrostSnowDepth?> SnowStations,
    IReadOnlyList<KorttidsvarselViewModel?> Forecasts);

public sealed record SkiAreaViewModel(KorttidsvarselViewModel? Forecast, FrostSnowDepth? Snow);

public sealed record SkiAreaPageViewModel(
    SkiAreaViewModel Conditions,
    string Name,
    string CameraUrl,
    string CameraLabel,
    string MapUrl,
    string MapProvider,
    bool HasGroomingStatus);
