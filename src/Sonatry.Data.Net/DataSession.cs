using System.Text.Json;

namespace Sonatry.Data.Net;

public sealed record DataSession(Guid Id, string Title, string State = "created",
    DateTimeOffset? CreatedAt = null, DateTimeOffset? FinishedAt = null,
    JsonElement? Metadata = null, long Revision = 0);
