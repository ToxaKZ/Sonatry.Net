using System.Text.Json;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using Sonatry.Native;

namespace Sonatry.Net;

public sealed class CoreEngine : IDisposable, IAsyncDisposable
{
    private readonly NativeLibraryClient native;
    private readonly object lifecycle = new();
    private Task? disposal;
    public ulong Id { get; }

    private CoreEngine(NativeLibraryClient native, ulong id) => (this.native, Id) = (native, id);

    public static CoreEngine Create(EngineConfiguration configuration, string? nativeLibraryPath = null)
        => CreateFromJson(JsonSerializer.SerializeToElement(configuration, NativeJson.Options), nativeLibraryPath);

    public static CoreEngine CreateFromJson(JsonElement configuration, string? nativeLibraryPath = null)
    {
        NativeLibraryClient? native = null;
        try
        {
            native = new("core", nativeLibraryPath);
            var result = native.Call("engine.create", new() { ["config"] = JsonNode.Parse(configuration.GetRawText()) });
            return new(native, result.GetProperty("engineId").GetUInt64());
        }
        catch (NativeCallException error) { native?.Dispose(); throw new CoreException(error.Code, error.Message, error); }
        catch { native?.Dispose(); throw; }
    }

    public JsonElement Modules() => Invoke("engine.modules");

    public CoreSession CreateSession(CoreSessionRequest request)
        => CreateSessionFromJson(JsonSerializer.SerializeToElement(request, NativeJson.Options));

    public CoreSession CreateSessionFromJson(JsonElement request)
    {
        var snapshot = Read<CoreSessionSnapshot>("session.create", new() { ["request"] = JsonNode.Parse(request.GetRawText()) });
        return new(this, snapshot.Id);
    }

    public async Task<CoreTranscriptDocument> TranscribeAsync(CoreSessionRequest request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var session = CreateSession(request);
        return await session.RunAsync(cancellationToken).ConfigureAwait(false);
    }

    public JsonElement Invoke(string operation, JsonObject? parameters = null)
    {
        lock (lifecycle) ObjectDisposedException.ThrowIf(disposal is not null, this);
        parameters = parameters?.DeepClone().AsObject() ?? new();
        parameters["engineId"] = Id;
        try { return native.Call(operation, parameters); }
        catch (NativeCallException error) { throw new CoreException(error.Code, error.Message, error); }
    }

    internal T Read<T>(string operation, JsonObject? parameters = null)
    {
        try { return NativeJson.Read<T>(Invoke(operation, parameters)); }
        catch (NativeCallException error) { throw new CoreException(error.Code, error.Message, error); }
    }

    internal JsonElement WriteAudioFrame(Guid sessionId, string trackId, ulong startSample, float[] samples, uint sampleRate, ushort channels)
    {
        ArgumentNullException.ThrowIfNull(samples);
        if (samples.Length is < 1 or > 480000) throw new ArgumentOutOfRangeException(nameof(samples));
        lock (lifecycle) ObjectDisposedException.ThrowIf(disposal is not null, this);
        try
        {
            return native.CallExport("sonatry_core_write_audio", pointer =>
                Marshal.GetDelegateForFunctionPointer<NativeCoreWriteAudio>(pointer)(Id, sessionId.ToString(), trackId,
                    startSample, sampleRate, channels, samples, (nuint)samples.Length));
        }
        catch (NativeCallException error) { throw new CoreException(error.Code, error.Message, error); }
    }

    internal CoreAudioFrame? ReadAudioFrame(Guid sessionId, float[] samples)
    {
        ArgumentNullException.ThrowIfNull(samples);
        if (samples.Length is < 1 or > 2097152) throw new ArgumentOutOfRangeException(nameof(samples));
        lock (lifecycle) ObjectDisposedException.ThrowIf(disposal is not null, this);
        try
        {
            var result = native.CallExport("sonatry_core_read_audio", pointer =>
                Marshal.GetDelegateForFunctionPointer<NativeCoreReadAudio>(pointer)(Id, sessionId.ToString(), samples, (nuint)samples.Length));
            var frame = result.GetProperty("frame");
            return frame.ValueKind == JsonValueKind.Null ? null : NativeJson.Read<CoreAudioFrame>(frame);
        }
        catch (NativeCallException error) { throw new CoreException(error.Code, error.Message, error); }
    }

    internal bool IsClosing { get { lock (lifecycle) return disposal is not null; } }

    public ValueTask DisposeAsync()
    {
        lock (lifecycle)
        {
            disposal ??= Task.Run(() =>
            {
                try { native.Call("engine.close", new() { ["engineId"] = Id }); }
                catch (NativeCallException error) { throw new CoreException(error.Code, error.Message, error); }
                finally { native.Dispose(); }
            });
            return new(disposal);
        }
    }

    public void Dispose() => DisposeAsync().AsTask().GetAwaiter().GetResult();
}
