namespace Sonatry;

public sealed record TranscriptDocument(int SchemaVersion, SessionSnapshot Session,
    IReadOnlyList<TranscriptSegment> Segments);
