namespace Sonatry.Data.Net;

public sealed record DataSourceReference(Guid SegmentId, int Revision, string Role = "primary");
