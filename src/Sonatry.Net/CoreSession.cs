using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using System.Text.Json;

namespace Sonatry.Net;

public sealed class CoreSession : IDisposable, IAsyncDisposable
{
    private readonly CoreEngine engine;
    private readonly object lifecycle = new();
    private Task? disposal;
    public Guid Id { get; }

    internal CoreSession(CoreEngine engine, Guid id) => (this.engine, Id) = (engine, id);

    private JsonObject Parameters()
    {
        lock (lifecycle) ObjectDisposedException.ThrowIf(disposal is not null, this);
        return new() { ["sessionId"] = Id.ToString() };
    }

    public CoreSessionSnapshot Snapshot() => engine.Read<CoreSessionSnapshot>("session.snapshot", Parameters());
    public CoreSessionSnapshot Start() => engine.Read<CoreSessionSnapshot>("session.start", Parameters());
    public CoreTranscriptDocument Transcript() => engine.Read<CoreTranscriptDocument>("session.transcript", Parameters());

    public JsonElement WriteAudioFrame(string trackId, ulong startSample, float[] samples, uint sampleRate = 16000, ushort channels = 1)
    {
        _ = Parameters();
        return engine.WriteAudioFrame(Id, trackId, startSample, samples, sampleRate, channels);
    }
    public Task<JsonElement> WriteAudioFrameAsync(string trackId, ulong startSample, float[] samples, uint sampleRate = 16000, ushort channels = 1)
        => Task.Run(() => WriteAudioFrame(trackId, startSample, samples, sampleRate, channels));
    public void CompleteInput(string trackId)
    {
        var parameters = Parameters();
        parameters["trackId"] = trackId;
        engine.Invoke("session.complete_input", parameters);
    }

    public CoreAudioFrame? ReadAudioFrame(float[] samples)
    {
        _ = Parameters();
        return engine.ReadAudioFrame(Id, samples);
    }

    public CoreEventPage ReadEvents(ulong after = 0, int limit = 256)
    {
        var parameters = Parameters();
        parameters["after"] = after;
        parameters["limit"] = limit;
        return engine.Read<CoreEventPage>("session.events", parameters);
    }

    public Task<CoreSessionSnapshot> StopAsync() => Task.Run(() => engine.Read<CoreSessionSnapshot>("session.stop", Parameters()));
    public Task<CoreSessionSnapshot> CancelAsync() => Task.Run(() => engine.Read<CoreSessionSnapshot>("session.cancel", Parameters()));

    public async Task<CoreSessionSnapshot> WaitAsync(CancellationToken cancellationToken = default)
    {
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var snapshot = await Task.Run(Snapshot, cancellationToken).ConfigureAwait(false);
            if (snapshot.IsTerminal) return snapshot;
            await Task.Delay(30, cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<CoreTranscriptDocument> RunAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Start();
        try { await WaitAsync(cancellationToken).ConfigureAwait(false); }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await CancelAsync().ConfigureAwait(false);
            throw;
        }
        return Transcript();
    }

    public async IAsyncEnumerable<CoreSessionEvent> EventsAsync(ulong after = 0,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var page = await Task.Run(() => ReadEvents(after), cancellationToken).ConfigureAwait(false);
            foreach (var item in page.Events)
            {
                after = item.Sequence;
                yield return item;
            }
            var snapshot = Snapshot();
            if (snapshot.IsTerminal && after >= snapshot.LastEventSequence) yield break;
            await Task.Delay(30, cancellationToken).ConfigureAwait(false);
        }
    }

    public ValueTask DisposeAsync()
    {
        lock (lifecycle)
        {
            disposal ??= Task.Run(() =>
            {
                if (engine.IsClosing) return;
                try { engine.Invoke("session.close", new() { ["sessionId"] = Id.ToString() }); }
                catch (ObjectDisposedException) when (engine.IsClosing) { }
                catch (CoreException error) when (error.Code == "not_found" && engine.IsClosing) { }
            });
            return new(disposal);
        }
    }

    public void Dispose() => DisposeAsync().AsTask().GetAwaiter().GetResult();
}
