using System.Text.Json;

namespace Sonatry.Data.Net;

public sealed record DataDocument(string Id, string Kind, string ScopeId, long Revision,
    JsonElement Payload, Guid? SessionId = null);
