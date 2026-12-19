namespace Sonatry.Presentation;

public sealed record PanelBlock(string Kind, string Text, IReadOnlyList<string>? Columns = null,
    IReadOnlyList<IReadOnlyList<string>>? Rows = null, IReadOnlyList<ChartSeries>? Series = null,
    double? Minimum = null, double? Maximum = null);
