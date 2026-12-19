namespace Sonatry.Audio.MacOS;

public sealed class CaptureArchiveTransform(string sourceId) : ISessionRequestTransform
{
    public int Order => 100;
    public SessionRequest Transform(SessionRequest request) => request with
    {
        Tracks = request.Tracks.Select(track => track.SourceId == sourceId ? AddOutput(track, request.Profile) : track).ToArray()
    };
    private static TrackInput AddOutput(TrackInput track, SessionProfile profile)
    {
        var graph = track.Pipeline ?? profile.Pipeline ?? new PipelineDefinition(
            [new("source", "$source"), new("segmenter", "segmenter:" + profile.SegmenterId), new("recognizer", "recognizer:" + profile.RecognizerId)],
            [new("source", "audio.frame", "segmenter", "audio.frame"), new("segmenter", "speech.segment", "recognizer", "speech.segment")],
            [new("recognizer", "transcript.segment")]);
        var sources = graph.Nodes.Where(node => node.ModuleId is "$source" or "source:$source" || node.ModuleId == track.SourceId || node.ModuleId == "source:" + track.SourceId).ToArray();
        if (sources.Length != 1) throw new SonatryException("invalid_capture_pipeline", "Live retention requires one source in each track graph.");
        var outputs = graph.Outputs ?? graph.Nodes.Where(node => node.ModuleId is "$recognizer" || node.ModuleId == profile.RecognizerId || node.ModuleId == "recognizer:" + profile.RecognizerId)
            .Select(node => new PipelineOutput(node.Id, "transcript.segment")).ToArray();
        return track with { Pipeline = graph with { Outputs = [.. outputs, new(sources[0].Id, "audio.frame", "archive.audio")] } };
    }
}
