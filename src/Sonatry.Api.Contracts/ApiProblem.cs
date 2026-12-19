
namespace Sonatry.Api;

public sealed record ApiProblem(string Code, string Message, string CorrelationId, bool SnapshotRequired = false);
