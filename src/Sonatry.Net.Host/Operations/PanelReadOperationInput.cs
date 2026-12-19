namespace Sonatry.Net.Host;

public sealed record PanelReadOperationInput(string PanelId, string Screen = "session", Guid? SessionId = null)
{
    public IReadOnlyList<SourceReference> Sources { get; init; } = [];
    public SourceReference? SelectedSource { get; init; }
}
