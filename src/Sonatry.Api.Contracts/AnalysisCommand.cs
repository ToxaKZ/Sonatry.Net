
namespace Sonatry.Api;

public sealed record AnalysisCommand(Guid SessionId, string IdempotencyKey, IReadOnlyList<string> Goals);
