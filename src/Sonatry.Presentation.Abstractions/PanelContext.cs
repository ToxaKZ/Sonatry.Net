namespace Sonatry.Presentation;

public sealed record PanelContext(string Screen, Guid? SessionId = null, string? PluginId = null, SessionSnapshot? Session = null)
{
    public IReadOnlyList<SourceReference> Sources { get; init; } = [];
    public SourceReference? SelectedSource { get; init; }
}
