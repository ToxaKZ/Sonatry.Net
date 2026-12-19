using System.Text.Json;

namespace Sonatry.Api;

public sealed record SessionEventMessage(string Event, long? Sequence, JsonElement Data);
