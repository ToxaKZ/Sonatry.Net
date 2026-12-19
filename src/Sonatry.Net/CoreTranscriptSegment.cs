namespace Sonatry.Net;

public sealed record CoreTranscriptSegment(Guid SegmentId, Guid SessionId, string TrackId,
    long StartUs, long EndUs, string Text, string Language, string? SpeakerId = null,
    int Revision = 1, bool IsFinal = true);
