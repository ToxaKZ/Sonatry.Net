namespace Sonatry;

public sealed record SessionSnapshot(Guid Id, string Title, SessionState State, SessionProfile Profile,
    IReadOnlyList<TrackInput> Tracks, DateTimeOffset CreatedAt, DateTimeOffset? FinishedAt,
    long LastEventSequence, int SegmentCount, SessionFailure? Failure);
