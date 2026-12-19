namespace Sonatry.Data.Net;

public sealed record DataArtifactWrite(DataArtifact Artifact, int? ExpectedVersion = null);
