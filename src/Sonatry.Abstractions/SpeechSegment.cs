namespace Sonatry;

public sealed record SpeechSegment(Guid Id, Guid SessionId, string TrackId, TimeSpan Start,
    ReadOnlyMemory<float> Samples, SegmentEndReason EndReason)
{
    public TimeSpan End => Start + TimeSpan.FromSeconds(Samples.Length / 16000d);
}
