using System.Text.Json;

namespace Sonatry.Net;

public sealed record CoreSessionEvent(ulong Sequence, string Type, Guid SessionId,
    DateTimeOffset Timestamp, JsonElement Payload);
