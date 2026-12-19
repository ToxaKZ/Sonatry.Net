namespace Sonatry;

public interface ISessionEventSubscription : IAsyncDisposable
{
    IAsyncEnumerable<SessionEvent> ReadAllAsync(CancellationToken cancellationToken = default);
}
