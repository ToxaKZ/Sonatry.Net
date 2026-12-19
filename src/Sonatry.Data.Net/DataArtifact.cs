using System.Text.Json;

namespace Sonatry.Data.Net;

public sealed record DataArtifact(Guid Id, Guid SessionId, string ScopeId, string Kind,
    int Version, string SourceHash, IReadOnlyList<DataSourceReference> Sources,
    JsonElement Provider, DateTimeOffset CreatedAt, JsonElement Content, bool NeedsReview = true,
    string ProcessorId = "", string ProcessorVersion = "", string ConfigurationHash = "", int PayloadSchemaVersion = 1);
