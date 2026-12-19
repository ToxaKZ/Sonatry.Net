using System.Text.Json;
using System.Buffers;
using System.Runtime.ExceptionServices;
using Sonatry.Net;

namespace Sonatry.Core;

public sealed class CallSession : ISessionView, IAsyncDisposable
{
    private readonly CoreSession native;
    private readonly SessionRequest request;
    private readonly IReadOnlyList<IAudioFrameObserver> audioObservers;
    private readonly CancellationTokenSource cancellation = new();
    private readonly object sync = new();
    private readonly Dictionary<Guid, TranscriptSegment> transcript = [];
    private readonly EventHub events;
    private readonly DateTimeOffset createdAt;
    private readonly TaskCompletionSource completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private SessionState state = SessionState.Created;
    private SessionFailure? failure;
    private DateTimeOffset? finishedAt;
    private Task? pump;
    private Task? disposal;
    private bool disposed;
    public Guid Id => native.Id;
    public Task Completion => completion.Task;
    public CancellationToken CancellationToken => cancellation.Token;

    public SessionSnapshot Snapshot
    {
        get
        {
            lock (sync) return new(Id, request.Title, state, request.Profile, request.Tracks,
                createdAt, finishedAt, events.Sequence, transcript.Count, failure);
        }
    }

    public IReadOnlyList<TranscriptSegment> Transcript
    {
        get { lock (sync) return transcript.Values.OrderBy(segment => segment.Start).ThenBy(segment => segment.TrackId, StringComparer.Ordinal).ToArray(); }
    }

    internal CallSession(CoreSession native, SessionRequest request, IReadOnlyList<IAudioFrameObserver> audioObservers)
    {
        this.native = native;
        this.request = request;
        this.audioObservers = audioObservers;
        createdAt = native.Snapshot().CreatedAt;
        events = new EventHub(Id);
        events.Publish("session.state", new { State = state, Failure = failure });
    }

    public EventSubscription Subscribe(int capacity = 64, long? afterSequence = null, IReadOnlyCollection<string>? eventTypes = null)
        => events.Subscribe(capacity, afterSequence, eventTypes);
    ISessionEventSubscription ISessionView.Subscribe(int capacity, long? afterSequence, IReadOnlyCollection<string>? eventTypes) => Subscribe(capacity, afterSequence, eventTypes);

    public async Task WriteAudioFrameAsync(string trackId, ulong startSample, float[] samples, uint sampleRate = 16000, ushort channels = 1)
    {
        try { await native.WriteAudioFrameAsync(trackId, startSample, samples, sampleRate, channels).ConfigureAwait(false); }
        catch (CoreException error) { throw new SonatryException(error.Code, error.Message, error); }
    }
    public void CompleteInput(string trackId)
    {
        try { native.CompleteInput(trackId); }
        catch (CoreException error) { throw new SonatryException(error.Code, error.Message, error); }
    }

    public void Start()
    {
        lock (sync)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (state != SessionState.Created)
                throw new SonatryException("invalid_state", "Only a created session can be started.");
            try
            {
                native.Start();
                state = SessionState.Starting;
                EnsurePump();
            }
            catch (CoreException error)
            {
                failure = new(error.Code, error.Message);
                SetState(SessionState.Failed, DateTimeOffset.UtcNow);
                events.Complete();
                completion.TrySetResult();
                throw new SonatryException(error.Code, error.Message, error);
            }
        }
    }

    private void EnsurePump() => pump ??= Task.Run(PumpAsync);

    public async Task CancelAsync()
    {
        Task nativeCancellation;
        Task cancelObservers;
        lock (sync)
        {
            if (IsTerminal(state)) return;
            nativeCancellation = native.CancelAsync();
            cancelObservers = cancellation.CancelAsync();
            EnsurePump();
        }
        try
        {
            try { await cancelObservers.ConfigureAwait(false); }
            finally { await nativeCancellation.ConfigureAwait(false); }
        }
        catch (CoreException error) { throw new SonatryException(error.Code, error.Message, error); }
        finally { await Completion.ConfigureAwait(false); }
    }

    public async Task StopAsync()
    {
        Task pending;
        lock (sync)
        {
            if (IsTerminal(state)) { pending = Completion; }
            else
            {
                pending = native.StopAsync();
                EnsurePump();
            }
        }
        try { await pending.ConfigureAwait(false); }
        catch (CoreException error) { throw new SonatryException(error.Code, error.Message, error); }
        await Completion.ConfigureAwait(false);
    }

    private async Task PumpAsync()
    {
        ulong after = 0;
        var audio = ArrayPool<float>.Shared.Rent(480000);
        long audioSequence = 0;
        var flushed = false;
        try
        {
            while (true)
            {
                DrainAudio();
                try
                {
                    var page = native.ReadEvents(after);
                    foreach (var item in page.Events)
                    {
                        Apply(item);
                        after = item.Sequence;
                    }
                }
                catch (CoreException error) when (error.Code == "replay_unavailable")
                {
                    var recovered = native.Transcript();
                    foreach (var segment in recovered.Segments) SaveSegment(segment);
                    after = recovered.Session.LastEventSequence;
                    if (!recovered.Session.IsTerminal) UpdateSnapshot(recovered.Session);
                }
                var snapshot = native.Snapshot();
                if (snapshot.IsTerminal && after >= snapshot.LastEventSequence)
                {
                    DrainAudio();
                    FlushAudio();
                    UpdateSnapshot(snapshot);
                    break;
                }
                await Task.Delay(20).ConfigureAwait(false);
            }
        }
        catch (Exception error)
        {
            try { await native.CancelAsync().ConfigureAwait(false); }
            catch (Exception) { }
            try { if (!flushed) FlushAudio(); }
            catch (Exception) { } // Keep the original session failure.
            lock (sync)
            {
                failure = new(error switch { CoreException nativeError => nativeError.Code, SonatryException hostError => hostError.Code, _ => "native_session_failed" }, error.Message);
                SetState(SessionState.Failed, DateTimeOffset.UtcNow);
            }
        }
        finally
        {
            ArrayPool<float>.Shared.Return(audio);
            events.Complete();
            completion.TrySetResult();
        }

        void FlushAudio()
        {
            flushed = true;
            Exception? firstError = null;
            foreach (var observer in audioObservers)
            {
                try { observer.Flush(Id); }
                catch (Exception error) { firstError ??= error; }
            }
            if (firstError is not null) ExceptionDispatchInfo.Throw(firstError);
        }

        void DrainAudio()
        {
            while (native.ReadAudioFrame(audio) is { } frame)
            {
                if (audioObservers.Count == 0) throw new SonatryException("audio_sink_unavailable", "Register an audio observer for named PCM outputs.");
                var value = new AudioFrame(Id, frame.TrackId, ++audioSequence,
                    TimeSpan.FromTicks(checked((long)(frame.StartSample / frame.SampleRate) * TimeSpan.TicksPerSecond +
                        (long)(frame.StartSample % frame.SampleRate) * TimeSpan.TicksPerSecond / frame.SampleRate)),
                    audio.AsSpan(0, frame.SampleCount).ToArray(), checked((int)frame.SampleRate), checked((int)frame.Channels)) { StartSample = frame.StartSample, OutputName = frame.Name };
                foreach (var observer in audioObservers) observer.Observe(value);
            }
        }
    }

    private void Apply(CoreSessionEvent item)
    {
        if (item.Type == "transcript.segment")
        {
            SaveSegment(item.Payload.Deserialize<CoreTranscriptSegment>(new JsonSerializerOptions(JsonSerializerDefaults.Web))
                ?? throw new SonatryException("invalid_native_response", "Native transcript segment is missing."));
            return;
        }
        if (item.Type == "session.state" && item.Payload.TryGetProperty("state", out var nativeState))
        {
            if (!Enum.TryParse<SessionState>(nativeState.GetString(), true, out var next))
                throw new SonatryException("invalid_native_response", "Unknown native session state.");
            // The host publishes the final snapshot only after every audio sink has flushed.
            if (IsTerminal(next)) return;
            lock (sync)
            {
                if (item.Payload.TryGetProperty("failure", out var value) && value.ValueKind == JsonValueKind.Object)
                    failure = new(value.GetProperty("code").GetString()!, value.GetProperty("message").GetString()!);
                SetState(next, item.Timestamp);
            }
            return;
        }
        events.Publish(item.Type, item.Payload.Clone());
    }

    private void SaveSegment(CoreTranscriptSegment value)
    {
        var segment = NativeSessionMapping.Segment(value);
        if (segment.SessionId != Id) throw new SonatryException("invalid_transcript", "Native segment belongs to another session.");
        lock (sync)
        {
            if (transcript.TryGetValue(segment.SegmentId, out var previous))
            {
                if (segment.TrackId != previous.TrackId)
                    throw new SonatryException("invalid_transcript_revision", "A transcript segment cannot change its track.");
                if (segment.Revision < previous.Revision || segment == previous) return;
                if (segment.Revision == previous.Revision)
                    throw new SonatryException("invalid_transcript_revision", "Transcript updates require a higher revision.");
            }
            transcript[segment.SegmentId] = segment;
            events.Publish("transcript.segment", segment);
        }
    }

    private void UpdateSnapshot(CoreSessionSnapshot snapshot)
    {
        lock (sync)
        {
            if (snapshot.Failure is { } nativeFailure) failure = new(nativeFailure.Code, nativeFailure.Message);
            var next = NativeSessionMapping.State(snapshot.State);
            if (state != next) SetState(next, snapshot.FinishedAt ?? DateTimeOffset.UtcNow);
            if (snapshot.FinishedAt.HasValue) finishedAt = snapshot.FinishedAt;
        }
    }

    private void SetState(SessionState next, DateTimeOffset at)
    {
        state = next;
        if (IsTerminal(next)) finishedAt = at;
        events.Publish("session.state", new { State = next, Failure = failure });
    }

    public static bool IsTerminal(SessionState state)
        => state is SessionState.Completed or SessionState.Canceled or SessionState.Failed or SessionState.Interrupted;

    public ValueTask DisposeAsync()
    {
        lock (sync)
        {
            disposed = true;
            disposal ??= DisposeSessionAsync();
            return new(disposal);
        }
    }

    private async Task DisposeSessionAsync()
    {
        try { await CancelAsync().ConfigureAwait(false); }
        finally
        {
            try { await native.DisposeAsync().ConfigureAwait(false); }
            finally { cancellation.Dispose(); }
        }
    }
}
