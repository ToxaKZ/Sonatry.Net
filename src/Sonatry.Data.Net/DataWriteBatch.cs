namespace Sonatry.Data.Net;

public sealed record DataWriteBatch
{
    public IReadOnlyList<DataSegmentWrite> Segments { get; init; } = [];
    public IReadOnlyList<DataArtifactWrite> Artifacts { get; init; } = [];
    public IReadOnlyList<DataDocumentWrite> Documents { get; init; } = [];
}
