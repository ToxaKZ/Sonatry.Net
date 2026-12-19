using Sonatry.Presentation;

namespace Sonatry.Audio.Meter;

public sealed class AudioMeterPanel(string id, AudioMeterStore store) : IPanelProvider
{
    public PanelDefinition Definition => new(id, "Уровень аудиосигнала", Order: 10);
    public ValueTask<PanelContent> ReadAsync(PanelContext context, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var tracks = context.SessionId.HasValue ? store.Get(context.SessionId.Value) : new Dictionary<string, MeterReading[]>();
        var blocks = new List<PanelBlock>();
        foreach (var (track, readings) in tracks.Where(p => p.Value.Length > 0))
        {
            var last = readings[^1];
            blocks.Add(new("text", $"{track}: RMS {last.RmsDbfs:F1} dBFS, peak {last.PeakDbfs:F1} dBFS"));
            blocks.Add(new("line", $"{track}: RMS / audio time (s)", Series:
                [new("RMS dBFS", readings.Select(r => new ChartPoint(r.Position.TotalSeconds, r.RmsDbfs)).ToArray())], Minimum: -80, Maximum: 0));
            var bins = Enumerable.Range(0, 16).Select(i => new ChartPoint((i + 0.5) / 16, readings.Sum(r => r.Histogram[i]))).ToArray();
            blocks.Add(new("histogram", $"{track}: распределение амплитуды, окно {readings.Length} фреймов", Series: [new("Samples / absolute amplitude", bins)]));
        }
        if (blocks.Count == 0) blocks.Add(new("text", "Аудиоданные ещё не поступили."));
        return ValueTask.FromResult(new PanelContent(blocks));
    }
}
