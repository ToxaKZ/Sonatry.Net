using System.Text.Json;

namespace Sonatry;

public sealed record DerivedArtifact(Guid Id, Guid SessionId, string ScopeId, string Kind, int Version,
    string SourceHash, IReadOnlyList<SourceReference> Sources, TextProviderDescriptor Provider,
    DateTimeOffset CreatedAt, JsonElement Content, bool NeedsReview = true);
