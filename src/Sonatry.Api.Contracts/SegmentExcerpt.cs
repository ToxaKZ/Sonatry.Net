
namespace Sonatry.Api;

public sealed record SegmentExcerpt(TranscriptSegment Segment, int TextOffset, int TotalCharacters, int? NextTextOffset);
