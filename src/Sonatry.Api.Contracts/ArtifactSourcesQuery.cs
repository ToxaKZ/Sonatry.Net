namespace Sonatry.Api;

public sealed record ArtifactSourcesQuery(string Kind, IReadOnlyList<SourceReference> Sources);
