using System.Text.Json;

namespace Sonatry;

public interface IOperationHandler : IPluginContribution
{
    OperationDefinition Definition { get; }
    string IPluginContribution.ContributionId => Definition.Id;
    string IPluginContribution.ContributionKind => "operation";
    ValueTask<JsonElement> InvokeAsync(JsonElement input, OperationContext context, CancellationToken cancellationToken);
}
