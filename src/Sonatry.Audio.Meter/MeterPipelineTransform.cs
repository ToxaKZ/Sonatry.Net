namespace Sonatry.Audio.Meter;

public sealed class MeterPipelineTransform(string instanceId, string sourceId) : ISessionRequestTransform
{
    public SessionRequest Transform(SessionRequest request)
        => request with { Tracks = request.Tracks.Select(track => track.SourceId == instanceId ? Expand(track, request.Profile) : track).ToArray() };

    private TrackInput Expand(TrackInput track, SessionProfile profile)
    {
        var graph = track.Pipeline ?? profile.Pipeline ?? new PipelineDefinition(
            [new("source", "source:$source"), new("segmenter", "segmenter:" + profile.SegmenterId), new("recognizer", "recognizer:" + profile.RecognizerId)],
            [new("source", "audio.frame", "segmenter", "audio.frame"), new("segmenter", "speech.segment", "recognizer", "speech.segment")],
            [new("recognizer", "transcript.segment")]);
        var sources = graph.Nodes.Where(node => node.ModuleId is "$source" or "source:$source" || node.ModuleId == instanceId || node.ModuleId == "source:" + instanceId).ToArray();
        if (sources.Length != 1) throw new SonatryException("invalid_meter_pipeline", "A metered source graph must contain one source node.");
        var source = sources[0];
        var index = 1;
        while (graph.Nodes.Any(node => node.Id == "meter" + index)) index++;
        var meterId = "meter" + index;
        var connections = (graph.Connections ?? []).Select(edge => edge.FromNode == source.Id && edge.FromPort == "audio.frame"
            ? edge with { FromNode = meterId } : edge).Append(new(source.Id, "audio.frame", meterId, "audio.frame")).ToArray();
        var outputs = graph.Outputs ?? graph.Nodes.Where(node => node.ModuleId == profile.RecognizerId || node.ModuleId == "recognizer:" + profile.RecognizerId)
            .Select(node => new PipelineOutput(node.Id, "transcript.segment")).ToArray();
        return track with { SourceId = sourceId, Pipeline = new(
            [.. graph.Nodes.Select(node => node.Id == source.Id ? node with { ModuleId = "source:$source" } : node), new(meterId, instanceId)],
            connections, [.. outputs, new(meterId, "audio.meter", instanceId + ".meter")]) };
    }
}
