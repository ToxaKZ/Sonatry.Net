using System.Text.Json;

namespace Sonatry.Data.Net;

public sealed record DataTrack(Guid SessionId, string Id, uint SampleRate = 16000,
    uint Channels = 1, string? Label = null, JsonElement? Metadata = null);
