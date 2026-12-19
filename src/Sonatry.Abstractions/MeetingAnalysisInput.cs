namespace Sonatry;

public sealed record MeetingAnalysisInput(TranscriptDocument Document, IReadOnlyList<string> Goals);
