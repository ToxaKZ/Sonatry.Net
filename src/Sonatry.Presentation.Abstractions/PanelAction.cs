namespace Sonatry.Presentation;

public sealed record PanelAction(string Id, string Label, IReadOnlyList<PanelInput>? Inputs = null, bool RequiresConfirmation = false)
{
    public bool ShowInCommands { get; init; }
}
