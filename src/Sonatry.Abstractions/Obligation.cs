namespace Sonatry;

public sealed record Obligation(Guid Id, Guid SessionId, string ScopeId, string Text, string ProposedText,
    IReadOnlyList<SourceReference> Sources, string? Owner, string? Due, string Status = "proposed",
    bool UserEdited = false, int Revision = 1, string? ExternalId = null)
{
    public string? ReviewedProposalKey { get; init; }
}
