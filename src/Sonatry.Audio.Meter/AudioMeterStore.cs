namespace Sonatry.Audio.Meter;

public sealed class AudioMeterStore(int window = 120)
{
    private readonly object sync = new();
    private readonly Dictionary<(Guid Session, string Track), Queue<MeterReading>> readings = new();
    public void Add(Guid session, string track, MeterReading reading)
    {
        lock (sync)
        {
            if (!readings.TryGetValue((session, track), out var queue))
            {
                if (readings.Count >= 1024) readings.Remove(readings.Keys.First());
                readings[(session, track)] = queue = new();
            }
            queue.Enqueue(reading); if (queue.Count > window) queue.Dequeue();
        }
    }
    public IReadOnlyDictionary<string, MeterReading[]> Get(Guid session)
    {
        lock (sync) return readings.Where(p => p.Key.Session == session).ToDictionary(p => p.Key.Track, p => p.Value.ToArray());
    }
    public static MeterReading Measure(AudioFrame frame)
    {
        double square = 0, peak = 0;
        var bins = new long[16];
        foreach (var sample in frame.Samples.Span)
        {
            var amplitude = Math.Abs((double)sample);
            square += amplitude * amplitude; peak = Math.Max(peak, amplitude);
            bins[Math.Clamp((int)(amplitude * 16), 0, 15)]++;
        }
        return new(frame.Position, Db(Math.Sqrt(square / frame.Samples.Length)), Db(peak), bins);
    }
    private static double Db(double amplitude) => amplitude > 0 ? Math.Max(-120, 20 * Math.Log10(amplitude)) : -120;
}
