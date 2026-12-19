namespace Sonatry.Configuration;

public sealed record PluginDefinition(string Type, string Category, string Description, IReadOnlyList<PluginParameter> Parameters)
{
    public IReadOnlyList<string>? Capabilities { get; init; }
    public IReadOnlyList<string> Roles { get; init; } = ["host"];

    public bool ProvidesCapability(string capability)
        => Capabilities is null
            ? string.Equals(Category, capability, StringComparison.Ordinal)
            : Capabilities.Contains(capability, StringComparer.Ordinal);
}
