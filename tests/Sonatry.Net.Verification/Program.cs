using System.Text.Json;
using Sonatry.Data.Net;
using Sonatry.Net;

var directory = Path.GetFullPath(args.Length > 0 ? args[0] : Path.Combine(Path.GetTempPath(), "sonatry-net-" + Guid.NewGuid()));
Directory.CreateDirectory(directory);
var path = Path.Combine(directory, "verification.db");
if (File.Exists(path)) throw new InvalidOperationException("Use a fresh verification directory.");
var sessionId = Guid.NewGuid();
var segmentId = Guid.NewGuid();
var artifactId = Guid.NewGuid();
using (var data = DataStore.Open(path))
{
    data.PutSession(new(sessionId, "SDK verification"));
    data.PutTrack(new(sessionId, "audio"));
    var segment = new DataSegment(segmentId, sessionId, "audio", 0, 1_000_000, "проверка поиска", "ru");
    data.Commit(new() { Segments = [new(segment, 0)] });
    var artifact = new DataArtifact(artifactId, sessionId, "local", "translation", 1, "source-hash",
        [new(segmentId, 1)], JsonSerializer.SerializeToElement(new { id = "test", model = "test", isLocal = true }),
        DateTimeOffset.UtcNow, JsonSerializer.SerializeToElement(new { text = "search verification" }));
    data.Commit(new() { Artifacts = [new(artifact, 0)] });
    Require(data.Search("проверка").GetProperty("items").GetArrayLength() == 1, "FTS5 search");
    data.Commit(new() { Segments = [new(segment with { Revision = 2, Text = "исправленная реплика" }, 1)] });
    Require(data.GetSegment(sessionId, segmentId, 1).GetProperty("text").GetString() == "проверка поиска", "historical source");
    Require(data.LatestArtifact(sessionId, "local", "translation").GetProperty("sources")[0].GetProperty("revision").GetInt32() == 1, "exact artifact source");
    var note = new DataDocument("note", "notes", "local", 1, JsonSerializer.SerializeToElement("first"), sessionId);
    data.Commit(new() { Documents = [new(note, 0)] });
    try
    {
        data.Commit(new() { Artifacts = [new(artifact with { Id = Guid.NewGuid(), Version = 2 }, 1)],
            Documents = [new(note with { Revision = 2 }, 0)] });
        throw new InvalidOperationException("Expected revision conflict.");
    }
    catch (DataException error) when (error.Code == "revision_conflict") { }
    Require(data.LatestArtifact(sessionId, "local", "translation").GetProperty("version").GetInt32() == 1, "transaction rollback");
    var pcm = new byte[] { 1, 0, 2, 0, 255, 127, 0, 128 };
    data.AppendAudio(sessionId, "audio", pcm, 0);
    data.AppendAudio(sessionId, "audio", pcm, 0);
    var buffer = new byte[4];
    data.ReadAudio(sessionId, "audio", 1, 2, buffer);
    Require(buffer.SequenceEqual(pcm.AsSpan(2, 4).ToArray()), "binary audio range");
    var wavPath = Path.Combine(directory, "import.wav");
    using (var writer = new BinaryWriter(File.Create(wavPath)))
    {
        writer.Write("RIFF"u8); writer.Write(36 + pcm.Length); writer.Write("WAVEfmt "u8); writer.Write(16);
        writer.Write((short)1); writer.Write((short)1); writer.Write(16000); writer.Write(32000);
        writer.Write((short)2); writer.Write((short)16); writer.Write("data"u8); writer.Write(pcm.Length); writer.Write(pcm);
    }
    data.PutTrack(new(sessionId, "import"));
    var imported = data.ImportAudio(sessionId, "import", wavPath);
    Require(imported.GetProperty("frameCount").GetUInt64() == 4, "WAV import frames");
    Require(data.AudioInfo(sessionId, "import").GetProperty("byteLength").GetUInt64() == 8, "WAV import persisted");
    try { using var duplicate = DataStore.Open(path); throw new InvalidOperationException("Expected store owner rejection."); }
    catch (DataException error) when (error.Code == "store_in_use") { }
    data.Dispose();
    data.Dispose();
}
using (var reopened = DataStore.Open(path))
{
    Require(reopened.GetSession(sessionId).GetProperty("title").GetString() == "SDK verification", "reopen");
    Require(reopened.AudioInfo(sessionId, "audio").GetProperty("frameCount").GetUInt64() == 4, "audio idempotence");
}
Console.WriteLine("PASS Data: FTS, revisions, atomic artifacts/documents, exact sources, binary audio, ownership, disposal/reopen");

if (args.Length >= 3)
{
    var wav = Path.GetFullPath(args[1]);
    var model = Path.GetFullPath(args[2]);
    await using var engine = CoreEngine.Create(new EngineConfiguration(new Dictionary<string, CorePlugin>
    {
        ["wav"] = new("wav", new()), ["fixed"] = new("fixed", new()),
        ["whisper"] = new("whisper", new() { ["modelPath"] = model })
    }));
    var request = new CoreSessionRequest("SDK speech", new("sdk", "whisper", Language: "en", ChunkSeconds: 30),
        [new("audio", "wav", wav)]);
    await using var first = engine.CreateSession(request);
    await using var second = engine.CreateSession(request with { Title = "Canceled independently" });
    first.Start(); second.Start();
    await second.CancelAsync();
    var completed = await first.WaitAsync().WaitAsync(TimeSpan.FromMinutes(3));
    Require(completed.State == CoreSessionState.Completed, "first session completed");
    Require(second.Snapshot().State == CoreSessionState.Canceled, "independent cancellation");
    var transcript = first.Transcript();
    var text = string.Join(" ", transcript.Segments.Select(segment => segment.Text));
    Require(text.Contains("country", StringComparison.OrdinalIgnoreCase), "real Whisper speech");
    var events = new List<CoreSessionEvent>();
    await foreach (var item in first.EventsAsync()) events.Add(item);
    Require(events.Count > 1 && events.Select(item => item.Sequence).SequenceEqual(events.Select(item => item.Sequence).Order()), "ordered event stream");
    Console.WriteLine("PASS Core: real Whisper, two sessions, independent cancellation, transcript and event stream");
    File.WriteAllText(Path.Combine(directory, "transcript.json"), JsonSerializer.Serialize(transcript, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }));
}
static void Require(bool condition, string message)
{ if (!condition) throw new InvalidOperationException("Failed: " + message); }
