using Sonatry.Configuration;

namespace Sonatry.Api;

public sealed record ConfigurationSnapshot(HostConfiguration Configuration, IReadOnlyList<PluginDefinition> PluginTypes, bool PendingReload)
{
    public IReadOnlyList<string> PluginIssues { get; init; } = [];
    public InterfaceSettings? ActiveInterfaces { get; init; }
    public string? Revision { get; init; }
}
