using System.Text.Json;
using System.Buffers.Binary;
using System.Text.RegularExpressions;
using Sonatry.Data.Net;

namespace Sonatry.Storage.Sqlite;

// Rust Data owns the database, transactions, search and retained PCM.
public sealed class SqliteMeetingArchive : IMeetingArchive, IArtifactStore, IArtifactSourceStore, IAudioFrameStore, INotesStore, IDisposable
{
    private const string NotesKind = "sonatry.notes.text";
    private const string ObligationsKind = "sonatry.notes.obligation";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly DataStore store;
    private readonly string defaultScope;
    private readonly NativeArchiveAudio audio;
    private readonly object sync = new();

    public SqliteMeetingArchive(string path, string defaultScope = "local")
    {
        this.defaultScope = defaultScope;
        path = Path.GetFullPath(path);
        try { store = DataStore.Open(path, path + ".audio"); }
        catch (DataException error) { throw Error(error); }
        audio = new(store, path + ".exports");
        try
        {
            foreach (var value in Sessions().Where(value => !ArtifactOnly(value)))
            {
                var snapshot = Snapshot(value);
                if (snapshot.State is SessionState.Created or SessionState.Starting or SessionState.Running or SessionState.Stopping)
                    SaveSession(snapshot with { State = SessionState.Interrupted, FinishedAt = DateTimeOffset.UtcNow,
                        Failure = new("host_interrupted", "Host stopped before processing finished. Saved text is partial; reprocessing is explicit.") });
            }
        }
        catch { store.Dispose(); throw; }
    }

    public void RegisterSession(SessionSnapshot snapshot) => Guard(() =>
    {
        lock (sync)
        {
            try { _ = store.GetSession(snapshot.Id); return; }
            catch (DataException error) when (error.Code == "not_found") { }
            PutSession(snapshot, artifactOnly: true);
        }
    });

    public void SaveSession(SessionSnapshot snapshot) => Guard(() => { lock (sync) PutSession(snapshot, artifactOnly: false); });
    private void PutSession(SessionSnapshot snapshot, bool artifactOnly)
    {
        store.PutSession(new(snapshot.Id, snapshot.Title, snapshot.State.ToString().ToLowerInvariant(), snapshot.CreatedAt,
            snapshot.FinishedAt, JsonSerializer.SerializeToElement(new { snapshot, artifactOnly }, Json)));
        var tracks = store.ListTracks(snapshot.Id).EnumerateArray().ToArray();
        foreach (var track in snapshot.Tracks)
        {
            var existing = tracks.FirstOrDefault(value => value.GetProperty("id").GetString() == track.Id);
            store.PutTrack(new(snapshot.Id, track.Id, existing.ValueKind == JsonValueKind.Undefined ? 16000 : existing.GetProperty("sampleRate").GetUInt32(),
                existing.ValueKind == JsonValueKind.Undefined ? 1 : existing.GetProperty("channels").GetUInt32(), track.Id,
                JsonSerializer.SerializeToElement(track, Json)));
        }
    }

    public void RegisterSegmentSource(TranscriptSegment segment) => SaveSegment(segment);
    public void SaveSegment(TranscriptSegment segment) => Guard(() =>
    {
        if (segment.Revision < 1 || segment.End <= segment.Start || segment.Start < TimeSpan.Zero || segment.Text.Length > 65536)
            throw new SonatryException("invalid_segment", "Invalid transcript revision, interval or text length.");
        lock (sync)
        {
            var current = 0;
            try { current = store.GetSegment(segment.SessionId, segment.SegmentId).GetProperty("revision").GetInt32(); }
            catch (DataException error) when (error.Code == "not_found") { }
            if (current >= segment.Revision) return;
            store.Commit(new() { Segments = [new(ToData(segment), current)] });
        }
    });

    public TranscriptDocument Get(Guid id) => Guard(() =>
    {
        lock (sync)
        {
            var value = store.GetSession(id);
            if (ArtifactOnly(value)) throw new SonatryException("not_found", "Archived meeting not found.");
            var segments = Pages((offset, limit) => store.ListSegments(id, offset, limit)).Select(Segment).ToArray();
            return new TranscriptDocument(1, Snapshot(value) with { SegmentCount = segments.Length }, segments);
        }
    });
    public IReadOnlyList<SessionSnapshot> List(int offset = 0, int limit = 50) => Guard(() =>
    {
        ValidatePage(offset, limit);
        // Metadata belongs to the host; filter hidden artifact sessions before paging.
        return (IReadOnlyList<SessionSnapshot>)Sessions().Where(value => !ArtifactOnly(value)).Select(Snapshot)
            .OrderByDescending(value => value.CreatedAt).ThenBy(value => value.Id).Skip(offset).Take(limit)
            .Select(snapshot => snapshot with { SegmentCount = Pages((page, size) => store.ListSegments(snapshot.Id, page, size)).Count() }).ToArray();
    });
    public IReadOnlyList<SearchHit> Search(string query, int offset = 0, int limit = 50) => Guard(() =>
    {
        ValidatePage(offset, limit);
        if (string.IsNullOrWhiteSpace(query) || query.Length > 256)
            throw new SonatryException("invalid_query", "Search must contain 1–256 characters.");
        var terms = Regex.Matches(query, @"[\p{L}\p{N}]+").Select(match => '"' + match.Value + '"').ToArray();
        if (terms.Length is 0 or > 16) throw new SonatryException("invalid_query", "Search must contain 1–16 words.");
        return (IReadOnlyList<SearchHit>)Pages((pageOffset, size) => store.Search(string.Join(" AND ", terms), offset: pageOffset, limit: size))
            .Where(hit => !ArtifactOnly(store.GetSession(hit.GetProperty("segment").GetProperty("sessionId").GetGuid())))
            .Skip(offset).Take(limit).Select(hit =>
            {
                var segment = Segment(hit.GetProperty("segment"));
                var session = Snapshot(store.GetSession(segment.SessionId));
                return new SearchHit(session.Id, segment.SegmentId, session.Title, segment.TrackId, segment.Start, segment.End,
                    segment.Text.Length > 2048 ? segment.Text[..2048] : segment.Text);
            }).ToArray();
    });

    public string GetNotes(Guid id) => GetNotesSnapshot(id).Text;
    public MeetingNotesSnapshot GetNotesSnapshot(Guid id) => Guard(() =>
    {
        _ = store.GetSession(id);
        try
        {
            var doc = store.GetDocument(id.ToString(), NotesKind, defaultScope);
            return new MeetingNotesSnapshot(doc.GetProperty("payload").GetString()!, doc.GetProperty("revision").GetInt32());
        }
        catch (DataException error) when (error.Code == "not_found") { return new("", 0); }
    });
    public void SetNotes(Guid id, string notes) { lock (sync) UpdateNotes(id, notes, GetNotesSnapshot(id).Revision); }
    public MeetingNotesSnapshot UpdateNotes(Guid id, string notes, int expectedRevision) => Guard(() =>
    {
        if (notes is null || notes.Length > 100000) throw new SonatryException("invalid_notes", "Notes exceed 100000 characters or are missing.");
        if (expectedRevision is < 0 or int.MaxValue) throw new SonatryException("invalid_revision", "Provide a nonnegative notes revision.");
        store.Commit(new() { Documents = [new(new(id.ToString(), NotesKind, defaultScope, expectedRevision + 1,
            JsonSerializer.SerializeToElement(notes), id), expectedRevision)] });
        return new MeetingNotesSnapshot(notes, expectedRevision + 1);
    });

    public void AppendAudio(AudioFrame frame) => Guard(() =>
    {
        if (frame.SampleRate is < 1 or > 384000 || frame.Channels is < 1 or > 8 || frame.Samples.Length % frame.Channels != 0)
            throw new SonatryException("invalid_audio", "Audio frames must contain complete PCM samples.");
        lock (sync)
        {
            var track = store.ListTracks(frame.SessionId).EnumerateArray().Single(value => value.GetProperty("id").GetString() == frame.TrackId);
            if (track.GetProperty("sampleRate").GetInt32() != frame.SampleRate || track.GetProperty("channels").GetInt32() != frame.Channels)
                store.PutTrack(new(frame.SessionId, frame.TrackId, (uint)frame.SampleRate, (uint)frame.Channels,
                    track.GetProperty("label").GetString(), track.GetProperty("metadata")));
            var position = frame.StartSample ?? checked((ulong)Math.Round(frame.Position.TotalSeconds * frame.SampleRate));
            var current = store.AudioInfo(frame.SessionId, frame.TrackId).GetProperty("frameCount").GetUInt64();
            if (position < current) throw new SonatryException("audio_clock_overlap", "Captured audio overlaps already committed frames.");
            var frameBytes = frame.Channels * 2;
            var silence = position > current ? new byte[1024 * 1024 / frameBytes * frameBytes] : [];
            while (current < position)
            {
                var frames = Math.Min(position - current, (ulong)(silence.Length / frameBytes));
                store.AppendAudio(frame.SessionId, frame.TrackId, frames == (ulong)(silence.Length / frameBytes)
                    ? silence : new byte[checked((int)frames * frameBytes)], current);
                current += frames;
            }
            var pcm = new byte[checked(frame.Samples.Length * 2)];
            for (var index = 0; index < frame.Samples.Length; index++)
            {
                var value = frame.Samples.Span[index];
                if (!float.IsFinite(value)) throw new SonatryException("invalid_audio", "Captured audio contains a nonfinite sample.");
                BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(index * 2),
                    (short)Math.Clamp((int)Math.Round(Math.Clamp(value, -1, 1) * 32768d), short.MinValue, short.MaxValue));
            }
            store.AppendAudio(frame.SessionId, frame.TrackId, pcm, current);
        }
    });

    public void RetainAudio(Guid id, string trackId, string sourcePath) => Guard(() =>
    {
        _ = Get(id);
        if (!store.ListAudio(id).EnumerateArray().Any(value => value.GetProperty("trackId").GetString() == trackId && value.GetProperty("frameCount").GetUInt64() > 0))
            store.ImportAudio(id, trackId, sourcePath);
    });
    public IReadOnlyList<RetainedAudio> GetAudio(Guid id) => Guard(() => audio.Get(id));
    public void Delete(Guid id) => Guard(() => { lock (sync) { store.DeleteSession(id); audio.DeleteExports(id); } });
    public void DeleteSessionArtifacts(Guid sessionId) => Guard(() =>
    {
        lock (sync)
        {
            store.Invoke("artifact.delete-session", new() { ["sessionId"] = sessionId.ToString() });
            store.Invoke("document.delete-session", new() { ["sessionId"] = sessionId.ToString(), ["scopeId"] = defaultScope, ["kind"] = ObligationsKind });
            try { if (ArtifactOnly(store.GetSession(sessionId))) store.DeleteSession(sessionId); }
            catch (DataException error) when (error.Code == "not_found") { }
        }
    });
    public void SaveArtifact(DerivedArtifact artifact, int? expectedVersion = null) => Guard(() =>
        store.Commit(new() { Artifacts = [new(ToData(artifact), expectedVersion)] }));
    public void CommitArtifact(DerivedArtifact artifact, int expectedVersion, IReadOnlyList<ObligationWrite> obligations) => Guard(() =>
    {
        if (obligations is null || obligations.Count > 10000 || obligations.Any(write => write is null || write.Value is null ||
                write.Value.SessionId != artifact.SessionId || write.Value.ScopeId != artifact.ScopeId) ||
            obligations.Select(write => write.Value.Id).Distinct().Count() != obligations.Count)
            throw new SonatryException("invalid_artifact_commit", "Provide distinct obligation changes owned by the artifact's meeting and scope.");
        store.Commit(new() { Artifacts = [new(ToData(artifact), expectedVersion)], Documents = obligations.Select(ToDocument).ToArray() });
    });
    public DerivedArtifact? GetLatestArtifact(Guid sessionId, string kind, string? scopeId = null) => Guard(() =>
    {
        var result = store.LatestArtifact(sessionId, scopeId ?? defaultScope, kind);
        return result.ValueKind == JsonValueKind.Null ? null : Artifact(result);
    });
    public IReadOnlyList<DerivedArtifact> ListArtifacts(string scopeId, string kind, int limit = 50) => Guard(() =>
    {
        ValidatePage(0, limit);
        return (IReadOnlyList<DerivedArtifact>)Pages((offset, size) => store.ListArtifacts(scopeId, kind: kind, offset: offset, limit: size))
            .Select(Artifact).GroupBy(value => value.SessionId).Select(group => group.OrderByDescending(value => value.Version)
                .ThenByDescending(value => value.CreatedAt).First()).OrderByDescending(value => value.CreatedAt).Take(limit).ToArray();
    });
    public IReadOnlyList<DerivedArtifact> ListSessionArtifacts(Guid sessionId, string kind, int offset = 0, int limit = 50, string? scopeId = null) => Guard(() =>
    {
        ValidatePage(offset, limit);
        return (IReadOnlyList<DerivedArtifact>)store.ListArtifacts(scopeId ?? defaultScope, sessionId, kind, offset: offset, limit: limit)
            .GetProperty("items").EnumerateArray().Select(Artifact).ToArray();
    });
    public IReadOnlyList<DerivedArtifact> FindSessionArtifacts(Guid sessionId, string kind, IReadOnlyList<SourceReference> sources, string? scopeId = null) => Guard(() =>
    {
        if (sources is null || sources.Count > 100 || sources.Any(source => source is null || source.Revision < 1))
            throw new SonatryException("invalid_sources", "Provide up to 100 exact source references with positive revisions.");
        if (sources.Count == 0) return (IReadOnlyList<DerivedArtifact>)[];
        return Pages((offset, size) => store.ListArtifacts(scopeId ?? defaultScope, sessionId, kind,
            sources.Distinct().Select(source => new DataSourceReference(source.SegmentId, source.Revision)).ToArray(), offset, size)).Select(Artifact).ToArray();
    });
    public IReadOnlyList<Obligation> ListObligations(string scopeId, Guid? sessionId = null, int offset = 0, int limit = 100) => Guard(() =>
    {
        ValidatePage(offset, limit);
        return (IReadOnlyList<Obligation>)store.ListDocuments(ObligationsKind, scopeId, sessionId, offset, limit).GetProperty("items")
            .EnumerateArray().Select(value => value.GetProperty("payload").Deserialize<Obligation>(Json)!).ToArray();
    });
    public void SaveObligation(Obligation obligation, int? expectedRevision = null) => Guard(() =>
        store.Commit(new() { Documents = [ToDocument(new(obligation, expectedRevision))] }));
    private static DataDocumentWrite ToDocument(ObligationWrite write)
    {
        var value = write.Value;
        if (write.ExpectedRevision is < 0 or int.MaxValue || value.Revision != (write.ExpectedRevision ?? 0) + 1)
            throw new SonatryException("invalid_revision", "Obligation revision must advance by one.");
        return new(new(value.Id.ToString(), ObligationsKind, value.ScopeId, value.Revision,
            JsonSerializer.SerializeToElement(value, Json), value.SessionId), write.ExpectedRevision ?? 0);
    }
    private IEnumerable<JsonElement> Sessions() => Pages((offset, size) => store.ListSessions(offset, size));
    private static IEnumerable<JsonElement> Pages(Func<int, int, JsonElement> read)
    {
        var offset = 0;
        while (true)
        {
            var page = read(offset, 100);
            foreach (var item in page.GetProperty("items").EnumerateArray()) yield return item;
            var next = page.GetProperty("nextOffset");
            if (next.ValueKind == JsonValueKind.Null) yield break;
            offset = next.GetInt32();
        }
    }
    private static bool ArtifactOnly(JsonElement value) => value.GetProperty("metadata").TryGetProperty("artifactOnly", out var marker) && marker.ValueKind == JsonValueKind.True;
    private static SessionSnapshot Snapshot(JsonElement value)
        => value.GetProperty("metadata").GetProperty("snapshot").Deserialize<SessionSnapshot>(Json)
            ?? throw new SonatryException("archive_corrupt", "Invalid session metadata.");
    private static DataSegment ToData(TranscriptSegment segment) => new(segment.SegmentId, segment.SessionId, segment.TrackId,
        segment.Start.Ticks / 10, segment.End.Ticks / 10, segment.Text, segment.Language, segment.Revision, segment.IsFinal, segment.SpeakerId);
    private static TranscriptSegment Segment(JsonElement value)
    {
        var segment = value.Deserialize<DataSegment>(Json) ?? throw new SonatryException("archive_corrupt", "Invalid segment.");
        return new(segment.SegmentId, segment.SessionId, segment.TrackId, TimeSpan.FromTicks(checked(segment.StartUs * 10)),
            TimeSpan.FromTicks(checked(segment.EndUs * 10)), segment.Text, segment.Language, segment.SpeakerId, segment.Revision, segment.IsFinal);
    }
    private static DataArtifact ToData(DerivedArtifact value) => new(value.Id, value.SessionId, value.ScopeId, value.Kind,
        value.Version, value.SourceHash, value.Sources.Select((source, index) => new DataSourceReference(source.SegmentId, source.Revision,
            index == 0 ? "primary" : "context")).ToArray(), JsonSerializer.SerializeToElement(value.Provider, Json), value.CreatedAt, value.Content, value.NeedsReview);
    private static DerivedArtifact Artifact(JsonElement value)
    {
        var artifact = value.Deserialize<DataArtifact>(Json) ?? throw new SonatryException("archive_corrupt", "Invalid artifact.");
        return new(artifact.Id, artifact.SessionId, artifact.ScopeId, artifact.Kind, artifact.Version, artifact.SourceHash,
            artifact.Sources.Select(source => new SourceReference(source.SegmentId, source.Revision)).ToArray(),
            artifact.Provider.Deserialize<TextProviderDescriptor>(Json)!, artifact.CreatedAt, artifact.Content, artifact.NeedsReview);
    }
    private static void ValidatePage(int offset, int limit)
    { if (offset < 0 || limit is < 1 or > 100) throw new SonatryException("invalid_page", "Offset must be nonnegative; limit 1–100."); }
    private static SonatryException Error(DataException error) => new(error.Code == "store_in_use" ? "archive_in_use" : error.Code, error.Message, error);
    private static T Guard<T>(Func<T> action) { try { return action(); } catch (DataException error) { throw Error(error); } }
    private static void Guard(Action action) { try { action(); } catch (DataException error) { throw Error(error); } }
    public void Dispose() => store.Dispose();
}
