namespace Sonatry.Api;

public sealed record PanelReadCommand(string Screen = "session", Guid? SessionId = null)
{
    public IReadOnlyList<SourceReference> Sources { get; init; } = [];
    public SourceReference? SelectedSource { get; init; }
}
