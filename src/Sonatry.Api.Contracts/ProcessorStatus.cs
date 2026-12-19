
namespace Sonatry.Api;

public sealed record ProcessorStatus(Guid SessionId, string ProcessorId, string Status, int Processed, string? Error = null);
