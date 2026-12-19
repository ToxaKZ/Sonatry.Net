using Sonatry.Configuration;

namespace Sonatry.Api;

public sealed record ConfigurationUpdate(HostConfiguration Configuration, bool Reload = false)
{
    public string? ExpectedRevision { get; init; }
}
