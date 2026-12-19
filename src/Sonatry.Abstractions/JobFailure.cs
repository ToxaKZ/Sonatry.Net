namespace Sonatry;

public sealed record JobFailure(string Code, string Message, string CorrelationId, bool SnapshotRequired = false);
