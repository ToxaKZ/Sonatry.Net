using Sonatry.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Sonatry.Core;

public sealed class CoreHost : IAsyncDisposable, INativeEngineControl
{
    private readonly CoreEngine engine;
    private readonly ISessionRequestTransform[] transforms;
    private readonly IAudioFrameObserver[] audioObservers;
    private readonly Dictionary<Guid, CallSession> sessions = [];
    private readonly object sync = new();
    private readonly List<SessionFailure> cleanupFailures = [];
    private bool disposed;
    private Task? disposal;
    public IReadOnlyList<ModuleDescriptor> Modules { get; }
    public IReadOnlyList<SessionFailure> CleanupFailures { get { lock (sync) return cleanupFailures.ToArray(); } }

    public CoreHost(NativeCoreConfiguration nativeConfiguration, IEnumerable<ModuleDescriptor> modules,
        IEnumerable<ISessionRequestTransform> transforms, IEnumerable<IAudioFrameObserver> audioObservers)
    {
        this.transforms = transforms.OrderBy(transform => transform.Order).ToArray();
        this.audioObservers = audioObservers.ToArray();
        Modules = Array.AsReadOnly(modules.ToArray());
        if (Modules.Any(module => string.IsNullOrWhiteSpace(module.Id) || module.ContractVersion != 1) ||
            Modules.GroupBy(module => (module.Kind, module.Id)).Any(group => group.Count() > 1))
            throw new SonatryException("invalid_modules", "Module IDs must be unique per kind and implement contract v1.");
        var configuration = nativeConfiguration.Configuration;
        try { engine = CoreEngine.Create(configuration); }
        catch (CoreException error) { throw new SonatryException(error.Code, error.Message, error); }
    }

    public JsonElement Invoke(string operation, JsonObject? parameters = null)
    {
        try { return engine.Invoke(operation, parameters); }
        catch (CoreException error) { throw new SonatryException(error.Code, error.Message, error); }
    }

    public CallSession CreateSession(SessionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateRequest(request);
        foreach (var transform in transforms)
            request = transform.Transform(request) ?? throw new SonatryException("invalid_session_transform", "A session transform returned no request.");
        ValidateRequest(request);
        var snapshot = request with
        {
            Tracks = Array.AsReadOnly(request.Tracks.Select(track => track with { Pipeline = CopyGraph(track.Pipeline) }).ToArray()),
            Profile = request.Profile with
            {
                Postprocessors = Array.AsReadOnly((request.Profile.Postprocessors ?? []).ToArray()),
                Pipeline = CopyGraph(request.Profile.Pipeline)
            }
        };
        lock (sync)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (sessions.Count >= 128)
                throw new SonatryException("session_limit", "Host contains 128 sessions; remove completed sessions first.");
            try
            {
                var native = engine.CreateSession(NativeSessionMapping.Request(snapshot));
                var session = new CallSession(native, snapshot, audioObservers);
                sessions.Add(session.Id, session);
                return session;
            }
            catch (CoreException error) { throw new SonatryException(error.Code, error.Message, error); }
        }
    }

    /// Checks the active modules and graph without starting processing or writing an archive session.
    public async Task ValidateSessionAsync(SessionRequest request)
    {
        var session = CreateSession(request);
        await RemoveSessionAsync(session.Id);
    }

    private static void ValidateRequest(SessionRequest request)
    {
        if (request.Profile is null || request.Tracks is null || request.Tracks.Count is < 1 or > 8 ||
            request.Tracks.Any(track => track is null))
            throw new SonatryException("invalid_session", "Provide a profile and between one and eight valid tracks.");
        ValidateGraph(request.Profile.Pipeline);
        foreach (var track in request.Tracks) ValidateGraph(track.Pipeline);
    }
    private static void ValidateGraph(PipelineDefinition? graph)
    {
        if (graph is not null && (graph.Nodes is null || graph.Nodes.Count is < 1 or > 32 || graph.Nodes.Any(node => node is null || string.IsNullOrWhiteSpace(node.Id) || string.IsNullOrWhiteSpace(node.ModuleId)) ||
            graph.Connections?.Any(edge => edge is null) == true || graph.Outputs?.Any(output => output is null) == true))
            throw new SonatryException("invalid_pipeline", "Provide valid graph nodes, connections and outputs.");
    }

    private static PipelineDefinition? CopyGraph(PipelineDefinition? graph)
        => graph is null ? null : new(Array.AsReadOnly(graph.Nodes.ToArray()),
            graph.Connections is null ? null : Array.AsReadOnly(graph.Connections.ToArray()),
            graph.Outputs is null ? null : Array.AsReadOnly(graph.Outputs.ToArray()));

    public CallSession GetSession(Guid id)
    {
        lock (sync) return sessions.TryGetValue(id, out var session) ? session :
            throw new SonatryException("not_found", "Session not found.");
    }

    public IReadOnlyList<SessionSnapshot> ListSessions()
    {
        lock (sync) return sessions.Values.Select(session => session.Snapshot).OrderByDescending(session => session.CreatedAt).ToArray();
    }

    public async Task RemoveSessionAsync(Guid id)
    {
        CallSession? session;
        lock (sync) sessions.Remove(id, out session);
        if (session is not null) await session.DisposeAsync();
    }

    public ValueTask DisposeAsync()
    {
        lock (sync)
        {
            disposed = true;
            disposal ??= DisposeSessionsAsync(sessions.Values.ToArray());
            return new(disposal);
        }
    }

    private async Task DisposeSessionsAsync(IReadOnlyList<CallSession> remaining)
    {
        try { await Task.WhenAll(remaining.Select(DisposeSessionAsync)); }
        finally
        {
            try { await engine.DisposeAsync(); }
            finally { lock (sync) sessions.Clear(); }
        }
    }

    private async Task DisposeSessionAsync(CallSession session)
    {
        try { await session.DisposeAsync(); }
        catch (Exception error)
        {
            lock (sync)
            {
                cleanupFailures.Add(new("session_cleanup_failed", error.GetType().Name));
                if (cleanupFailures.Count > 16) cleanupFailures.RemoveAt(0);
            }
        }
    }
}
