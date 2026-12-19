
namespace Sonatry.Api;

public sealed record TranscriptPage(SessionSnapshot Session, IReadOnlyList<TranscriptSegment> Segments, int Offset, int Limit, int? NextOffset);
