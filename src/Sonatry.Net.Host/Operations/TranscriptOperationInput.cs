namespace Sonatry.Net.Host;

public sealed record TranscriptOperationInput(Guid SessionId, int Offset = 0, int Limit = 50);
