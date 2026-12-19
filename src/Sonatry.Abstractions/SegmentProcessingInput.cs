namespace Sonatry;

public sealed record SegmentProcessingInput(TranscriptSegment Segment, IReadOnlyList<TranscriptSegment> RecentContext);
