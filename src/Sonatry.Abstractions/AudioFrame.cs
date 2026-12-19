namespace Sonatry;

// A frame owns its array. Producers must never reuse or mutate it after yielding.
// All source adapters deliver normalized, finite, mono float samples at 16 kHz.
public sealed record AudioFrame(Guid SessionId, string TrackId, long Sequence, TimeSpan Position,
    ReadOnlyMemory<float> Samples, int SampleRate = 16000, int Channels = 1)
{
    public string? OutputName { get; init; }
    public ulong? StartSample { get; init; }
}
