namespace Sonatry.Presentation;

internal sealed record PanelReadKey(string Id, string Screen, Guid? SessionId, string? PluginId,
    SourceReference? SelectedSource, string Sources)
{
    public static PanelReadKey From(string id, PanelContext context) => new(id, context.Screen, context.SessionId,
        context.PluginId, context.SelectedSource, string.Join(';', context.Sources.Select(source => $"{source.SegmentId:N}:{source.Revision}")));
}
