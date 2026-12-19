namespace Sonatry.Presentation;

public sealed record PanelContent(IReadOnlyList<PanelBlock> Blocks, IReadOnlyList<PanelAction>? Actions = null)
{
    public IReadOnlyList<SegmentAnnotation> Annotations { get; init; } = [];
}
