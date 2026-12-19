using Sonatry.Configuration;

namespace Sonatry.Net.Host;

/// Transport policies; embedded defaults never start a listener.
public sealed class HostControlOptions
{
    public Func<Guid, string>? ResolveImport { get; set; }
    public Func<InterfaceSettings>? ActiveInterfaces { get; init; }
    public Action<HostConfiguration>? ConfigurationChanged { get; init; }
    public Func<Guid, Task>? AfterDelete { get; set; }
    public Func<Exception, Guid, JobFailure>? MapJobFailure { get; init; }
    public bool McpControlEnabled { get; init; }
    public int MaximumImportBytes { get; init; } = int.MaxValue;
    public IReadOnlyList<string> Unsupported { get; init; } = [];
    public IReadOnlyList<string> AvailableInterfaces { get; init; } = [];
}
