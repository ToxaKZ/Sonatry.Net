namespace Sonatry.Presentation;

// Both terminal and graphical hosts render these data; processing plugins never depend on Console or Avalonia.
public interface IPanelProvider : IPluginContribution
{
    PanelDefinition Definition { get; }
    string IPluginContribution.ContributionId => Definition.Id;
    string IPluginContribution.ContributionKind => "panel";
    ValueTask<PanelContent> ReadAsync(PanelContext context, CancellationToken cancellationToken);
    Task InvokeAsync(PanelContext context, string actionId, IReadOnlyDictionary<string, string> input, CancellationToken cancellationToken)
        => Task.FromException(new SonatryException("unsupported_panel_action", "This panel has no such action."));
}
