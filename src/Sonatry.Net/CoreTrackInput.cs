using System.Text.Json;

namespace Sonatry.Net;

public sealed record CoreTrackInput(string Id, string SourceId, string Location, long OffsetUs = 0, JsonElement? Pipeline = null);
