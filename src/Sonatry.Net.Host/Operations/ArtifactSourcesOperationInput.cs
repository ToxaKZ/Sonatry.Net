namespace Sonatry.Net.Host;

public sealed record ArtifactSourcesOperationInput(Guid SessionId, string Kind, IReadOnlyList<SourceReference> Sources);
