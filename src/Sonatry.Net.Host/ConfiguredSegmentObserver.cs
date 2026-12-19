using Sonatry.Application;
using Sonatry.Core;

namespace Sonatry.Net.Host;

internal sealed class ConfiguredSegmentObserver(Func<SegmentPostprocessingObserver> observer) : ISessionObserver
{
    private readonly Lazy<SegmentPostprocessingObserver> active = new(observer);
    public void Validate(SessionRequest request) { if (request.Profile.Postprocessors?.Count > 0) active.Value.Validate(request); }
    public Task ObserveAsync(ISessionView session, CancellationToken token) => session.Snapshot.Profile.Postprocessors?.Count > 0
        ? active.Value.ObserveAsync(session, token) : Task.CompletedTask;
    public void ForgetSession(Guid sessionId) { if (active.IsValueCreated) active.Value.ForgetSession(sessionId); }
}
