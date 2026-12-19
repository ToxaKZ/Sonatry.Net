namespace Sonatry;

public sealed record TranscriptNotice(Guid Id, Guid SessionId, Guid SegmentId, string RuleId,
    TimeSpan Position, string Context);
