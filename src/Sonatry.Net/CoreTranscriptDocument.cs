namespace Sonatry.Net;

public sealed record CoreTranscriptDocument(int SchemaVersion, CoreSessionSnapshot Session,
    IReadOnlyList<CoreTranscriptSegment> Segments);
