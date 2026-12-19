namespace Sonatry;

public sealed record SessionEvent(Guid EventId, Guid SessionId, long Sequence, DateTimeOffset OccurredAt,
    string Type, object Payload, int SchemaVersion = 1, string? CorrelationId = null);
