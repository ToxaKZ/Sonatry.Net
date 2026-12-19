using System.Text.Json;

namespace Sonatry;

public interface ISessionQuery : IPluginContribution
{
    SessionQueryDefinition Definition { get; }
    string IPluginContribution.ContributionId => Definition.Id;
    string IPluginContribution.ContributionKind => "query";
    ValueTask<JsonElement> ReadAsync(Guid sessionId, CancellationToken cancellationToken);
}
