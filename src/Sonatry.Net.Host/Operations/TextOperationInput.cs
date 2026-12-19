namespace Sonatry.Net.Host;

public sealed record TextOperationInput(Guid SessionId, string Text, int ExpectedRevision);
