namespace Sonatry.Data.Net;

public sealed record DataSegmentWrite(DataSegment Segment, int ExpectedRevision);
