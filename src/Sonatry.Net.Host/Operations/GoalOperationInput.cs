namespace Sonatry.Net.Host;

public sealed record GoalOperationInput(Guid SessionId, string Goal, string Status, int ExpectedRevision);
