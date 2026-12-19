namespace Sonatry.Presentation;

public sealed record ChartSeries(string Label, IReadOnlyList<ChartPoint> Points);
