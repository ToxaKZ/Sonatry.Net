using Sonatry.Core;

namespace Sonatry.Application;

internal sealed class SessionWork(CallSession session, CancellationToken shutdown) : IDisposable
{
    public CallSession Session { get; } = session;
    public CancellationTokenSource Cancellation { get; } = CancellationTokenSource.CreateLinkedTokenSource(shutdown, session.CancellationToken);
    public Task Persistence { get; set; } = Task.CompletedTask;
    public Task Observation { get; set; } = Task.CompletedTask;
    public Task Settlement { get; set; } = Task.CompletedTask;
    public bool Rejected { get; set; }
    public bool CanEvict => !Rejected && CallSession.IsTerminal(Session.Snapshot.State) &&
        Persistence.IsCompletedSuccessfully && Observation.IsCompleted;
    public void Dispose() => Cancellation.Dispose();
}
