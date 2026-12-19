namespace Sonatry.Application;

public sealed record PostprocessingState(Guid SessionId, string ProcessorId, string Status, int Processed, string? Error = null);
