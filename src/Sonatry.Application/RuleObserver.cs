using Sonatry.Core;

namespace Sonatry.Application;

public sealed class RuleObserver(Func<IEnumerable<ITranscriptRule>> rules, NotificationBuffer output) : ISessionObserver
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, string> failures = new();
    public string? Error(Guid sessionId) => failures.GetValueOrDefault(sessionId);
    public void ForgetSession(Guid sessionId) => failures.TryRemove(sessionId, out _);
    public void Validate(SessionRequest request) { }
    public async Task ObserveAsync(ISessionView session, CancellationToken token)
    {
        try { await TranscriptRules.ObserveAsync(session, rules().ToArray(), notice => { output.Add(notice); return Task.CompletedTask; }, token); }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception error) { failures[session.Id] = error.Message; }
    }
}
