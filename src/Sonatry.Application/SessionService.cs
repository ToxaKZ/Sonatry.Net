using System.Collections.Concurrent;
using Sonatry.Core;

namespace Sonatry.Application;

public sealed class SessionService(CoreHost host, IMeetingArchive? archive = null, IEnumerable<ISessionObserver>? observers = null,
    IArtifactStore? artifacts = null) : ISessionReader, IAsyncDisposable
{
    public const int MaximumCachedCompletedSessions = 64;
    private readonly ConcurrentDictionary<Guid, SessionWork> work = new();
    private readonly CancellationTokenSource shutdown = new();
    private readonly SemaphoreSlim eviction = new(1, 1);
    private readonly object lifecycle = new();
    private readonly Queue<SessionFailure> cleanupFailures = new();
    private readonly ISessionObserver[] observers = observers?.ToArray() ?? [];
    private Task? disposal;
    public IReadOnlyList<ModuleDescriptor> Modules => host.Modules;
    public IReadOnlyList<SessionFailure> CleanupFailures { get { lock (lifecycle) return cleanupFailures.ToArray(); } }

    public CallSession Create(SessionRequest request, bool keepAudio = false)
    {
        lock (lifecycle)
        {
            ObjectDisposedException.ThrowIf(disposal is not null, this);
            foreach (var observer in observers) observer.Validate(request);
            if (keepAudio && (archive is null || request.Tracks.Any(t => !File.Exists(t.Location))))
                throw new SonatryException("audio_retention_unavailable", "Audio retention requires an archive and local file tracks.");
            var session = host.CreateSession(request);
            var current = new SessionWork(session, shutdown.Token);
            work[session.Id] = current;
            try
            {
                if (archive is not null || artifacts is not null)
                {
                    SaveSession(session.Snapshot);
                    if (keepAudio) foreach (var track in request.Tracks) archive!.RetainAudio(session.Id, track.Id, track.Location);
                    var events = session.Subscribe(256);
                    current.Persistence = Task.Run(() => PersistAsync(session, events));
                }
                var started = new List<Task>();
                try
                {
                    foreach (var observer in observers) started.Add(observer.ObserveAsync(session, current.Cancellation.Token));
                }
                finally { current.Observation = Task.WhenAll(started); }
                current.Settlement = SettleAsync(current);
                return session;
            }
            catch
            {
                current.Rejected = true;
                _ = session.CancelAsync();
                current.Settlement = SettleAsync(current);
                throw;
            }
        }
    }

    private async Task PersistAsync(CallSession session, EventSubscription events)
    {
        try
        {
            while (true)
            {
                try
                {
                    await foreach (var item in events.ReadAllAsync())
                    {
                        if (item.Payload is TranscriptSegment segment) SaveSegment(segment);
                        else if (item.Type == "session.state") SaveSession(session.Snapshot);
                    }
                    break;
                }
                catch (SonatryException error) when (error.Code == "subscriber_lag")
                {
                    await events.DisposeAsync();
                    // Subscribe before reading the snapshot so concurrent revisions remain queued.
                    events = session.Subscribe(256);
                    SaveSnapshot();
                }
            }
        }
        finally
        {
            await events.DisposeAsync();
            await session.Completion;
            SaveSnapshot();
        }

        void SaveSnapshot()
        {
            foreach (var segment in session.Transcript) SaveSegment(segment);
            SaveSession(session.Snapshot);
        }
    }

    private void SaveSegment(TranscriptSegment segment)
    {
        archive?.SaveSegment(segment);
        if (artifacts is IArtifactSourceStore sources && !ReferenceEquals(archive, artifacts)) sources.RegisterSegmentSource(segment);
    }

    private void SaveSession(SessionSnapshot snapshot)
    {
        archive?.SaveSession(snapshot);
        if (artifacts is not null && !ReferenceEquals(archive, artifacts)) artifacts.RegisterSession(snapshot);
    }

    private async Task SettleAsync(SessionWork current)
    {
        try
        {
            await current.Session.Completion;
            if (current.Session.Snapshot.State is SessionState.Canceled or SessionState.Failed)
                await current.Cancellation.CancelAsync();
            await Task.WhenAll(current.Persistence, current.Observation);
        }
        catch (OperationCanceledException) when (current.Cancellation.IsCancellationRequested) { }
        catch (Exception error) { ReportCleanup(error, "session work"); }
        finally
        {
            if (current.Rejected)
            {
                await host.RemoveSessionAsync(current.Session.Id);
                if (work.TryRemove(current.Session.Id, out var removed)) removed.Dispose();
            }
            else await EvictCompletedAsync();
        }
    }

    private async Task EvictCompletedAsync()
    {
        if (archive is null) return;
        await eviction.WaitAsync();
        try
        {
            var completed = work.Values.Where(item => item.CanEvict)
                .OrderBy(item => item.Session.Snapshot.FinishedAt).ToArray();
            foreach (var item in completed.Take(Math.Max(0, completed.Length - MaximumCachedCompletedSessions)))
            {
                await DrainObservationAsync(item);
                await host.RemoveSessionAsync(item.Session.Id);
                ForgetObservers(item.Session.Id);
                if (work.TryRemove(item.Session.Id, out var removed)) removed.Dispose();
            }
        }
        finally { eviction.Release(); }
    }

    public CallSession Get(Guid id) => host.GetSession(id);
    public IReadOnlyList<SessionSnapshot> List() => host.ListSessions();
    ISessionView ISessionReader.GetSession(Guid id) => Get(id);
    IReadOnlyList<SessionSnapshot> ISessionReader.ListSessions() => List();
    public CallSession Start(SessionRequest request) { var session = Create(request); session.Start(); return session; }
    public async Task CancelAsync(Guid id)
    {
        if (!work.TryGetValue(id, out var current)) { await Get(id).CancelAsync(); return; }
        try
        {
            await CancelObservationAsync(current);
            await current.Session.CancelAsync();
        }
        finally
        {
            try { await current.Persistence; }
            finally { await DrainObservationAsync(current); }
        }
    }
    public async Task StopAsync(Guid id)
    {
        await Get(id).StopAsync();
        await WaitForCompletionAsync(id);
    }
    public async Task WaitForCompletionAsync(Guid id)
    {
        if (work.TryGetValue(id, out var current))
        {
            await current.Session.Completion;
            await current.Persistence;
        }
        else if (archive is not null) _ = archive.Get(id);
        else await Get(id).Completion;
    }
    public async Task WaitForObserversAsync(Guid id)
    {
        if (!work.TryGetValue(id, out var current)) return;
        await current.Observation;
        await current.Settlement;
    }
    public TranscriptDocument GetTranscript(Guid id)
    {
        try { var session = Get(id); return new(1, session.Snapshot, session.Transcript); }
        catch (SonatryException error) when (error.Code == "not_found" && archive is not null) { return archive.Get(id); }
    }
    internal async Task ReleaseForDeletionAsync(Guid id)
    {
        if (!work.TryGetValue(id, out var current)) return;
        if (!CallSession.IsTerminal(current.Session.Snapshot.State))
            throw new SonatryException("invalid_state", "Stop the session before releasing its runtime state.");
        await CancelObservationAsync(current);
        try { await current.Persistence; }
        catch (Exception error) { ReportCleanup(error, "persistence"); }
        await DrainObservationAsync(current);
        try { await host.RemoveSessionAsync(id); }
        finally
        {
            ForgetObservers(id);
            if (work.TryRemove(id, out var removed)) removed.Dispose();
        }
    }
    public ValueTask DisposeAsync()
    {
        lock (lifecycle)
        {
            disposal ??= Task.Run(DisposeSessionsAsync);
            return new(disposal);
        }
    }
    private async Task DisposeSessionsAsync()
    {
        try { await host.DisposeAsync(); }
        catch (Exception error) { ReportCleanup(error, "core"); }
        finally
        {
            try
            {
                try { await shutdown.CancelAsync(); }
                catch (Exception error) { ReportCleanup(error, "cancellation"); }
                try { await Task.WhenAll(work.Values.Select(item => item.Settlement)); }
                catch (Exception error) { ReportCleanup(error, "session work"); }
            }
            finally
            {
                foreach (var item in work.Values) item.Dispose();
                shutdown.Dispose();
            }
        }
    }

    private async Task CancelObservationAsync(SessionWork current)
    {
        if (current.Observation.IsCompleted) return;
        try { await current.Cancellation.CancelAsync(); }
        catch (Exception error) { ReportCleanup(error, "observer cancellation"); }
    }
    private async Task DrainObservationAsync(SessionWork current)
    {
        try { await current.Observation; }
        catch (OperationCanceledException) when (current.Cancellation.IsCancellationRequested) { }
        catch (Exception error) { ReportCleanup(error, "observer"); }
    }
    private void ForgetObservers(Guid id)
    {
        foreach (var observer in observers)
        {
            try { observer.ForgetSession(id); }
            catch (Exception error) { ReportCleanup(error, "observer release"); }
        }
    }
    private void ReportCleanup(Exception error, string component)
    {
        lock (lifecycle)
        {
            cleanupFailures.Enqueue(new("cleanup_failed", $"{component}: {error.GetType().Name}"));
            while (cleanupFailures.Count > 16) cleanupFailures.Dequeue();
        }
    }
}
