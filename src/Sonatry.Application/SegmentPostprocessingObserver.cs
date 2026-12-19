using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Sonatry.Core;

namespace Sonatry.Application;

public sealed class SegmentPostprocessingObserver(Func<string, ISegmentPostprocessor> resolve, IArtifactStore store, string scopeId) : ISessionObserver
{
    private readonly ConcurrentDictionary<(Guid Session, string Processor), PostprocessingState> states = new();
    public IReadOnlyList<PostprocessingState> States(Guid sessionId) => states.Values.Where(s => s.SessionId == sessionId).ToArray();
    public void ForgetSession(Guid sessionId)
    {
        foreach (var key in states.Keys.Where(key => key.Session == sessionId)) states.TryRemove(key, out _);
    }
    public void Validate(SessionRequest request)
    {
        var ids = request.Profile.Postprocessors ?? [];
        if (ids.Count > 8 || ids.Distinct().Count() != ids.Count) throw new SonatryException("invalid_postprocessors", "Select up to 8 distinct postprocessor instances.");
        foreach (var id in ids) _ = resolve(id);
    }
    public Task ObserveAsync(ISessionView session, CancellationToken cancellationToken)
        => Task.WhenAll((session.Snapshot.Profile.Postprocessors ?? []).Select(id => RunAsync(session, resolve(id), cancellationToken)));
    private async Task RunAsync(ISessionView session, ISegmentPostprocessor processor, CancellationToken token)
    {
        var key = (session.Id, processor.Id);
        var state = new PostprocessingState(session.Id, processor.Id, "running", 0);
        states[key] = state;
        var context = new Queue<TranscriptSegment>();
        var processed = new HashSet<(Guid Id, int Revision)>();
        await using var events = session.Subscribe(32, eventTypes: ["transcript.segment"]);
        try
        {
            await foreach (var item in events.ReadAllAsync(token))
            {
                if (item.Payload is not TranscriptSegment segment || !segment.IsFinal || !processed.Add((segment.SegmentId, segment.Revision))) continue;
                if (store is IArtifactSourceStore sources) sources.RegisterSegmentSource(segment);
                var result = await processor.ProcessAsync(new(segment, context.ToArray()), token);
                if (result.Source != new SourceReference(segment.SegmentId, segment.Revision) || string.IsNullOrWhiteSpace(result.Text))
                    throw new SonatryException("invalid_postprocessing_result", "Postprocessor returned invalid source ownership or empty text.");
                result = result with { Start = segment.Start, End = segment.End };
                var sourceJson = JsonSerializer.SerializeToUtf8Bytes(new { segment, context = context.ToArray() });
                var sourceHash = Convert.ToHexStringLower(SHA256.HashData(sourceJson));
                var identity = Encoding.UTF8.GetBytes($"{processor.Id}:{processor.ConfigurationFingerprint}:{sourceHash}");
                var id = new Guid(SHA256.HashData(identity).AsSpan(0, 16));
                // Source registration completes before the derived result is committed.
                store.SaveArtifact(new(id, session.Id, scopeId, processor.Id, segment.Revision, sourceHash,
                    [result.Source, .. result.ContextSources], processor.Provider, DateTimeOffset.UtcNow, JsonSerializer.SerializeToElement(result)));
                context.Enqueue(segment); while (context.Count > 4) context.Dequeue();
                states[key] = state = state with { Processed = state.Processed + 1 };
            }
            states[key] = state with { Status = "completed" };
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { states[key] = state with { Status = "canceled" }; }
        catch (Exception error)
        {
            states[key] = state with { Status = error is SonatryException { Code: "subscriber_lag" } ? "lagging" : "failed", Error = error.Message };
        }
    }
}
