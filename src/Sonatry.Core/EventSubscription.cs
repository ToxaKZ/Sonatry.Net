using System.Threading.Channels;

namespace Sonatry.Core;

public sealed class EventSubscription : ISessionEventSubscription
{
    private readonly ChannelReader<SessionEvent> reader;
    private readonly Action unsubscribe;
    internal EventSubscription(ChannelReader<SessionEvent> reader, Action unsubscribe)
        => (this.reader, this.unsubscribe) = (reader, unsubscribe);
    public IAsyncEnumerable<SessionEvent> ReadAllAsync(CancellationToken cancellationToken = default)
        => reader.ReadAllAsync(cancellationToken);
    public ValueTask DisposeAsync() { unsubscribe(); return ValueTask.CompletedTask; }
}
