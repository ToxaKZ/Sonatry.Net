namespace Sonatry;

public sealed record PipelineDefinition(
    IReadOnlyList<PipelineNode> Nodes,
    IReadOnlyList<PipelineConnection>? Connections = null,
    IReadOnlyList<PipelineOutput>? Outputs = null);
