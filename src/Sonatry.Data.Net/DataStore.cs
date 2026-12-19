using System.Text.Json;
using System.Text.Json.Nodes;
using System.Runtime.InteropServices;
using Sonatry.Native;

namespace Sonatry.Data.Net;

public sealed class DataStore : IDisposable, IAsyncDisposable
{
    private readonly NativeLibraryClient native;
    private readonly object lifecycle = new();
    private Task? disposal;
    public ulong Id { get; }
    public int SchemaVersion { get; }

    private DataStore(NativeLibraryClient native, ulong id, int schemaVersion)
        => (this.native, Id, SchemaVersion) = (native, id, schemaVersion);

    public static DataStore Open(string path, string? audioDirectory = null, string? nativeLibraryPath = null)
    {
        NativeLibraryClient? native = null;
        try
        {
            native = new("data", nativeLibraryPath);
            var result = native.Call("store.open", new()
            {
                ["path"] = Path.GetFullPath(path),
                ["audioDirectory"] = audioDirectory is null ? null : Path.GetFullPath(audioDirectory)
            });
            return new(native, result.GetProperty("storeId").GetUInt64(), result.GetProperty("schemaVersion").GetInt32());
        }
        catch (NativeCallException error) { native?.Dispose(); throw new DataException(error.Code, error.Message, error); }
        catch { native?.Dispose(); throw; }
    }

    public JsonElement Invoke(string operation, JsonObject? parameters = null)
    {
        var request = Parameters(parameters);
        try { return native.Call(operation, request); }
        catch (NativeCallException error) { throw new DataException(error.Code, error.Message, error); }
    }

    private JsonObject Parameters(JsonObject? parameters)
    {
        lock (lifecycle) ObjectDisposedException.ThrowIf(disposal is not null, this);
        var result = parameters?.DeepClone().AsObject() ?? new();
        result["storeId"] = Id;
        return result;
    }

    private static JsonNode Node<T>(T value) => JsonSerializer.SerializeToNode(value, NativeJson.Options)!;

    public JsonElement PutSession(DataSession session, long? expectedRevision = null)
        => Invoke("session.put", new() { ["session"] = Node(session), ["expectedRevision"] = expectedRevision });

    public JsonElement GetSession(Guid sessionId)
        => Invoke("session.get", new() { ["sessionId"] = sessionId.ToString() });

    public JsonElement ListSessions(int offset = 0, int limit = 50)
        => Invoke("session.list", new() { ["offset"] = offset, ["limit"] = limit });

    public void DeleteSession(Guid sessionId)
        => Invoke("session.delete", new() { ["sessionId"] = sessionId.ToString() });

    public JsonElement PutTrack(DataTrack track) => Invoke("track.put", new() { ["track"] = Node(track) });

    public JsonElement ListTracks(Guid sessionId)
        => Invoke("track.list", new() { ["sessionId"] = sessionId.ToString() });

    public JsonElement Commit(DataWriteBatch batch)
        => Invoke("batch.commit", JsonSerializer.SerializeToNode(batch, NativeJson.Options)!.AsObject());

    public JsonElement GetSegment(Guid sessionId, Guid segmentId, int? revision = null)
        => Invoke("segment.get", new()
        {
            ["sessionId"] = sessionId.ToString(), ["segmentId"] = segmentId.ToString(), ["revision"] = revision
        });

    public JsonElement ListSegments(Guid sessionId, int offset = 0, int limit = 100)
        => Invoke("segment.list", new() { ["sessionId"] = sessionId.ToString(), ["offset"] = offset, ["limit"] = limit });

    public JsonElement Search(string query, Guid? sessionId = null, int offset = 0, int limit = 50)
        => Invoke("search.query", new()
        {
            ["query"] = query, ["sessionId"] = sessionId?.ToString(), ["offset"] = offset, ["limit"] = limit
        });

    public JsonElement LatestArtifact(Guid sessionId, string scopeId, string kind)
        => Invoke("artifact.latest", new()
        {
            ["sessionId"] = sessionId.ToString(), ["scopeId"] = scopeId, ["kind"] = kind
        });

    public JsonElement ListArtifacts(string scopeId, Guid? sessionId = null, string? kind = null,
        IReadOnlyList<DataSourceReference>? sources = null, int offset = 0, int limit = 100)
        => Invoke("artifact.list", new()
        {
            ["scopeId"] = scopeId, ["sessionId"] = sessionId?.ToString(), ["kind"] = kind,
            ["sources"] = Node(sources ?? []), ["offset"] = offset, ["limit"] = limit
        });

    public JsonElement GetDocument(string id, string kind, string scopeId)
        => Invoke("document.get", new() { ["id"] = id, ["kind"] = kind, ["scopeId"] = scopeId });

    public JsonElement ListDocuments(string kind, string scopeId, Guid? sessionId = null, int offset = 0, int limit = 100)
        => Invoke("document.list", new()
        {
            ["kind"] = kind, ["scopeId"] = scopeId, ["sessionId"] = sessionId?.ToString(),
            ["offset"] = offset, ["limit"] = limit
        });

    public JsonElement ImportAudio(Guid sessionId, string trackId, string path)
        => Invoke("audio.import", new()
        {
            ["sessionId"] = sessionId.ToString(), ["trackId"] = trackId, ["path"] = Path.GetFullPath(path)
        });

    public JsonElement ListAudio(Guid sessionId)
        => Invoke("audio.list", new() { ["sessionId"] = sessionId.ToString() });

    public JsonElement AudioInfo(Guid sessionId, string trackId)
        => Invoke("audio.info", new() { ["sessionId"] = sessionId.ToString(), ["trackId"] = trackId });

    public JsonElement AppendAudio(Guid sessionId, string trackId, byte[] pcm16, ulong expectedFrames)
    {
        ArgumentNullException.ThrowIfNull(pcm16);
        if (pcm16.Length > 8 * 1024 * 1024) throw new ArgumentOutOfRangeException(nameof(pcm16));
        var request = Parameters(new()
        {
            ["sessionId"] = sessionId.ToString(), ["trackId"] = trackId, ["expectedFrames"] = expectedFrames
        }).ToJsonString(NativeJson.Options);
        try
        {
            return native.CallExport("sonatry_data_audio_append", pointer =>
                Marshal.GetDelegateForFunctionPointer<NativeAudioAppend>(pointer)(request, pcm16, (nuint)pcm16.Length));
        }
        catch (NativeCallException error) { throw new DataException(error.Code, error.Message, error); }
    }

    public JsonElement ReadAudio(Guid sessionId, string trackId, ulong startFrame, ulong frameCount, byte[] buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (buffer.Length > 8 * 1024 * 1024) throw new ArgumentOutOfRangeException(nameof(buffer));
        var request = Parameters(new()
        {
            ["sessionId"] = sessionId.ToString(), ["trackId"] = trackId,
            ["startFrame"] = startFrame, ["frameCount"] = frameCount
        }).ToJsonString(NativeJson.Options);
        try
        {
            return native.CallExport("sonatry_data_audio_read", pointer =>
                Marshal.GetDelegateForFunctionPointer<NativeAudioRead>(pointer)(request, buffer, (nuint)buffer.Length));
        }
        catch (NativeCallException error) { throw new DataException(error.Code, error.Message, error); }
    }

    public ValueTask DisposeAsync()
    {
        lock (lifecycle)
        {
            disposal ??= Task.Run(() =>
            {
                try { native.Call("store.close", new() { ["storeId"] = Id }); }
                catch (NativeCallException error) { throw new DataException(error.Code, error.Message, error); }
                finally { native.Dispose(); }
            });
            return new(disposal);
        }
    }

    public void Dispose() => DisposeAsync().AsTask().GetAwaiter().GetResult();
}
