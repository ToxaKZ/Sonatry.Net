namespace Sonatry;

public interface IArtifactStore
{
    void RegisterSession(SessionSnapshot snapshot);
    void DeleteSessionArtifacts(Guid sessionId);
    void SaveArtifact(DerivedArtifact artifact, int? expectedVersion = null);
    DerivedArtifact? GetLatestArtifact(Guid sessionId, string kind, string? scopeId = null);
    IReadOnlyList<DerivedArtifact> ListArtifacts(string scopeId, string kind, int limit = 50);
    IReadOnlyList<DerivedArtifact> ListSessionArtifacts(Guid sessionId, string kind, int offset = 0, int limit = 50, string? scopeId = null);
    // Returns the latest result for each exact primary source; context-only references do not match.
    IReadOnlyList<DerivedArtifact> FindSessionArtifacts(Guid sessionId, string kind, IReadOnlyList<SourceReference> sources, string? scopeId = null);
}
