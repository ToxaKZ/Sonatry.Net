namespace Sonatry.Audio.Meter;

public sealed record MeterReading(TimeSpan Position, double RmsDbfs, double PeakDbfs, IReadOnlyList<long> Histogram);
