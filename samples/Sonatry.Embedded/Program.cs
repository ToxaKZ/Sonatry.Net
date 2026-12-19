using System.Text.Json;
using Sonatry.Data.Net;
using Sonatry.Net;

if (args.Length != 3)
{
    Console.Error.WriteLine("Usage: Sonatry.Embedded model.bin input.wav new-archive.db");
    return 2;
}
await using var engine = CoreEngine.Create(new EngineConfiguration(new Dictionary<string, CorePlugin>
{
    ["wav"] = new("wav", new()), ["fixed"] = new("fixed", new()),
    ["whisper"] = new("whisper", new() { ["modelPath"] = Path.GetFullPath(args[0]) })
}));
await using var session = engine.CreateSession(new("Embedded WAV", new("local", "whisper", ChunkSeconds: 30),
    [new("audio", "wav", Path.GetFullPath(args[1]))]));
var transcript = await session.RunAsync();
if (transcript.Session.State != CoreSessionState.Completed)
{
    Console.Error.WriteLine(transcript.Session.Failure?.Message ?? transcript.Session.State.ToString());
    return 1;
}
using var data = DataStore.Open(args[2]);
data.PutSession(new(session.Id, transcript.Session.Title, "completed", transcript.Session.CreatedAt, transcript.Session.FinishedAt));
data.ImportAudio(session.Id, "audio", args[1]);
data.Commit(new() { Segments = transcript.Segments.Select(segment => new DataSegmentWrite(new(segment.SegmentId, segment.SessionId,
    segment.TrackId, segment.StartUs, segment.EndUs, segment.Text, segment.Language, segment.Revision, segment.IsFinal, segment.SpeakerId), 0)).ToArray() });
Console.WriteLine(JsonSerializer.Serialize(transcript, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }));
return 0;
