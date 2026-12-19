namespace Sonatry;

public interface ITranscriptRule
{
    IReadOnlyList<TranscriptNotice> Evaluate(TranscriptSegment segment);
}
