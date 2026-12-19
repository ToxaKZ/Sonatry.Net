
namespace Sonatry.Api;

public sealed record PanelActionCommand(string Screen, Guid? SessionId, string ActionId, IReadOnlyDictionary<string, string> Input, bool Confirmed = false)
{
    public IReadOnlyList<SourceReference> Sources { get; init; } = [];
    public SourceReference? SelectedSource { get; init; }
}
