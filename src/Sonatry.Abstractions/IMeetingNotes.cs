namespace Sonatry;

/// Optional meeting application services supplied by the Notes module.
public interface IMeetingNotes
{
    TextProviderDescriptor Provider { get; }
    Task<DerivedArtifact> AnalyzeAsync(Guid sessionId, string scopeId, IReadOnlyList<string> goals, CancellationToken cancellationToken = default);
    AnalysisResult Get(Guid sessionId, string? scopeId = null);
    IReadOnlyList<Obligation> Obligations(string scopeId, int offset = 0, int limit = 100);
    IReadOnlyList<Obligation> TaskProposals(Guid sessionId, string scopeId, int offset = 0, int limit = 100);
    Obligation ReviewTaskProposal(Guid sessionId, string scopeId, Guid id, int revision, string decision);
    void EditObligation(string scopeId, Guid id, int revision, string text, string? owner, string? due, string status);
    DerivedArtifact EditDraft(Guid sessionId, string followUp, int? expectedRevision = null);
    DerivedArtifact EditGoal(Guid sessionId, string goal, string status, int? expectedRevision = null);
    object Agenda(string scopeId);
}
