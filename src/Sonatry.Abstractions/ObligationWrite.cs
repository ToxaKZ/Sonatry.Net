namespace Sonatry;

public sealed record ObligationWrite(Obligation Value, int? ExpectedRevision = null);
