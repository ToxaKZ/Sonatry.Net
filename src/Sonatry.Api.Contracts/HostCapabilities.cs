using Sonatry.Configuration;
namespace Sonatry.Api;

public sealed record HostCapabilities(Guid HostId, string ScopeId, IReadOnlyList<ModuleDescriptor> Modules, IReadOnlyDictionary<string, SessionProfile> Profiles, string ActiveProfile, bool McpControlEnabled, int MaxImportBytes, IReadOnlyList<string> Unsupported, IReadOnlyList<string>? Permissions = null)
{
    public InterfaceSettings? Interfaces { get; init; }
}
