namespace Sonatry;

public sealed record JobSnapshot(Guid Id, Guid SessionId, string Kind, string Status, DateTimeOffset CreatedAt,
    DateTimeOffset? FinishedAt = null, Guid? ArtifactId = null, JobFailure? Error = null);
