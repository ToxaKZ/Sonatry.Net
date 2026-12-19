namespace Sonatry;

public interface INotesStore
{
    void CommitArtifact(DerivedArtifact artifact, int expectedVersion, IReadOnlyList<ObligationWrite> obligations);
    IReadOnlyList<Obligation> ListObligations(string scopeId, Guid? sessionId = null, int offset = 0, int limit = 100);
    void SaveObligation(Obligation obligation, int? expectedRevision = null);
}
