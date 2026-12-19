namespace Sonatry;

public sealed record TranscriptSegment(Guid SegmentId, Guid SessionId, string TrackId, TimeSpan Start,
    TimeSpan End, string Text, string Language, string? SpeakerId = null, int Revision = 1, bool IsFinal = true);
