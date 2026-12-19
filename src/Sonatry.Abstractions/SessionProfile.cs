namespace Sonatry;

public sealed record SessionProfile(string Id = "local", string RecognizerId = "whisper",
    string Language = "auto", int ChunkSeconds = 30, int AudioQueueCapacity = 2, string SegmenterId = "fixed",
    IReadOnlyList<string>? Postprocessors = null)
{
    public PipelineDefinition? Pipeline { get; init; }
}
