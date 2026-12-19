namespace Sonatry.Data.Net;

public sealed record DataSegment(Guid SegmentId, Guid SessionId, string TrackId,
    long StartUs, long EndUs, string Text, string Language, int Revision = 1,
    bool IsFinal = true, string? SpeakerId = null);
