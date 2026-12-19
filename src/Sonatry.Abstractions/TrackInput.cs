using System.Text.Json.Serialization;

namespace Sonatry;

[method: JsonConstructor]
public sealed record TrackInput(string Id, string SourceId, string Location, TimeSpan Offset)
{
    public PipelineDefinition? Pipeline { get; init; }
    public TrackInput(string Id, string SourceId, string Location) : this(Id, SourceId, Location, TimeSpan.Zero) { }
}
