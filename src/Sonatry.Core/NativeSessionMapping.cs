using System.Text.Json;
using Sonatry.Net;

namespace Sonatry.Core;

internal static class NativeSessionMapping
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    internal static CoreSessionRequest Request(SessionRequest request)
    {
        var profile = request.Profile;
        var graph = profile.Pipeline is null ? null : profile.Pipeline with
        {
            Nodes = profile.Pipeline.Nodes.Select(node => node with { ModuleId = InstanceId(node.ModuleId, profile) }).ToArray(),
            Connections = profile.Pipeline.Connections ?? [],
            Outputs = profile.Pipeline.Outputs ?? profile.Pipeline.Nodes
                .Where(node => node.ModuleId is "$recognizer" || node.ModuleId == "recognizer:" + profile.RecognizerId || node.ModuleId == profile.RecognizerId)
                .Select(node => new PipelineOutput(node.Id, "transcript.segment", "transcript")).ToArray()
        };
        var mapped = new CoreSessionProfile(profile.Id, profile.RecognizerId, profile.SegmenterId,
            profile.Language, profile.ChunkSeconds, profile.AudioQueueCapacity,
            graph is null ? null : JsonSerializer.SerializeToElement(graph, Json));
        return new(request.Title, mapped, request.Tracks.Select(track => new CoreTrackInput(track.Id,
            track.SourceId, track.Location, track.Offset.Ticks / 10,
            track.Pipeline is null ? null : JsonSerializer.SerializeToElement(track.Pipeline with
            {
                Nodes = track.Pipeline.Nodes.Select(node => node with { ModuleId = InstanceId(node.ModuleId, profile) }).ToArray(),
                Connections = track.Pipeline.Connections ?? [],
                Outputs = track.Pipeline.Outputs ?? []
            }, Json))).ToArray());
    }

    private static string InstanceId(string id, SessionProfile profile)
    {
        if (id == "$segmenter") return profile.SegmenterId;
        if (id == "$recognizer") return profile.RecognizerId;
        foreach (var prefix in new[] { "source:", "segmenter:", "recognizer:" })
            if (id.StartsWith(prefix, StringComparison.Ordinal)) return id[prefix.Length..];
        return id;
    }

    internal static TranscriptSegment Segment(CoreTranscriptSegment segment)
        => new(segment.SegmentId, segment.SessionId, segment.TrackId,
            TimeSpan.FromTicks(checked(segment.StartUs * 10)), TimeSpan.FromTicks(checked(segment.EndUs * 10)),
            segment.Text, segment.Language, segment.SpeakerId, segment.Revision, segment.IsFinal);

    internal static SessionState State(CoreSessionState state) => state switch
    {
        CoreSessionState.Created => SessionState.Created,
        CoreSessionState.Starting => SessionState.Starting,
        CoreSessionState.Running => SessionState.Running,
        CoreSessionState.Stopping => SessionState.Stopping,
        CoreSessionState.Completed => SessionState.Completed,
        CoreSessionState.Canceled => SessionState.Canceled,
        CoreSessionState.Failed => SessionState.Failed,
        _ => throw new SonatryException("invalid_native_response", "Unknown native session state.")
    };
}
