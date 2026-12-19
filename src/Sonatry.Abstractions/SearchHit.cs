namespace Sonatry;

public sealed record SearchHit(Guid SessionId, Guid SegmentId, string Title, string TrackId,
    TimeSpan Start, TimeSpan End, string Text);
