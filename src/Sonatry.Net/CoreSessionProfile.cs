using System.Text.Json;

namespace Sonatry.Net;

public sealed record CoreSessionProfile(string Id, string RecognizerId, string SegmenterId = "fixed",
    string Language = "auto", int ChunkSeconds = 5, int AudioQueueCapacity = 4,
    JsonElement? Pipeline = null);
