using System.Text.Json.Serialization;

namespace Sonatry;

[method: JsonConstructor]
public sealed record SegmentProcessingResult(string Text, string? Language, string Operation,
    SourceReference Source, IReadOnlyList<SourceReference> ContextSources, TimeSpan Start, TimeSpan End)
{
    public SegmentProcessingResult(string Text, string? Language, string Operation, SourceReference Source,
        IReadOnlyList<SourceReference> ContextSources, TimeSpan? Start = null, TimeSpan? End = null)
        : this(Text, Language, Operation, Source, ContextSources, Start ?? TimeSpan.Zero, End ?? TimeSpan.Zero) { }
}
