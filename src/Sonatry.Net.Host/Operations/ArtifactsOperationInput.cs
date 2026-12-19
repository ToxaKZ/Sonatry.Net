namespace Sonatry.Net.Host;

public sealed record ArtifactsOperationInput(Guid SessionId, string Kind, int Offset = 0, int Limit = 10);
