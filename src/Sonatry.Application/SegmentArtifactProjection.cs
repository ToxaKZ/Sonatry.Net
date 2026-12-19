using System.Text.Json;

namespace Sonatry.Application;

public static class SegmentArtifactProjection
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static IReadOnlyList<SegmentProcessingResult> Current(IEnumerable<DerivedArtifact> artifacts, Guid sessionId,
        IReadOnlyList<TranscriptSegment> transcript, string operation)
    {
        var revisions = transcript.Where(segment => segment.SessionId == sessionId)
            .ToDictionary(segment => segment.SegmentId, segment => segment.Revision);
        var results = new List<(DerivedArtifact Artifact, SegmentProcessingResult Result)>();
        foreach (var artifact in artifacts.Where(artifact => artifact.SessionId == sessionId))
        {
            SegmentProcessingResult? result;
            try { result = artifact.Content.Deserialize<SegmentProcessingResult>(JsonOptions); }
            catch (JsonException) { continue; }
            if (result?.Source is null || result.Operation != operation || string.IsNullOrWhiteSpace(result.Text) ||
                !revisions.TryGetValue(result.Source.SegmentId, out var revision) || revision != result.Source.Revision)
                continue;
            results.Add((artifact, result));
        }
        return results.GroupBy(item => item.Result.Source)
            .Select(group => group.OrderByDescending(item => item.Artifact.CreatedAt)
                .ThenByDescending(item => item.Artifact.Id).First().Result)
            .OrderBy(result => result.Start).ToArray();
    }
}
