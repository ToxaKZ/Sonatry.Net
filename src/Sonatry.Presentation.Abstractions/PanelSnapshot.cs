namespace Sonatry.Presentation;

public sealed record PanelSnapshot(PanelDefinition Definition, PanelContent? Content, string? Error = null);
