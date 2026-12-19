namespace Sonatry.Net.Host;

public sealed record ProposalOperationInput(Guid SessionId, Guid ProposalId, int Revision, string Decision);
