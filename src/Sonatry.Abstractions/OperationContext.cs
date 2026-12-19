namespace Sonatry;

public sealed record OperationContext(IReadOnlyList<string> Permissions, bool Confirmed, IServiceProvider Services)
{
    public string Name { get; init; } = "embedded";
}
