namespace Sonatry;

public sealed record AnalysisResult(DerivedArtifact Artifact, bool IsStale)
{
    public IReadOnlyList<AnalysisWarning> Warnings { get; init; } = [];
}
