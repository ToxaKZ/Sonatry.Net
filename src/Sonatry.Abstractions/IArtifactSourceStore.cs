namespace Sonatry;

// Stores with exact source validation persist originals before derived results.
public interface IArtifactSourceStore
{
    void RegisterSegmentSource(TranscriptSegment segment);
}
