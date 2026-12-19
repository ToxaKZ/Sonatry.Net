namespace Sonatry.Net.Host;

public sealed record IdempotentCommand(string Hash, string Status, Guid? ResourceId = null)
{
    public DateTimeOffset? CreatedAt { get; init; }
}
