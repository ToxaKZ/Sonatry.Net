namespace Sonatry.Presentation;

public sealed record PanelDefinition(string Id, string Title, string Screen = "session", string Region = "side", int Order = 0)
{
    public string? CommandTitle { get; init; }
}
