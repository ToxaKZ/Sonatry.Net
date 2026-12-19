using System.Threading.Channels;

namespace Sonatry.Core;

internal sealed class EventHub(Guid sessionId)
{
    private readonly object sync = new();
    private readonly List<EventSubscriber> subscribers = [];
    private readonly Queue<SessionEvent> history = new();
    private bool completed;
    private long sequence;
    public long Sequence { get { lock (sync) return sequence; } }

    public void Publish(string type, object payload)
    {
        lock (sync)
        {
            if (completed) return;
            var item = new SessionEvent(Guid.NewGuid(), sessionId, ++sequence, DateTimeOffset.UtcNow,
                type, payload, CorrelationId: sessionId.ToString());
            history.Enqueue(item);
            if (history.Count > 256) history.Dequeue();
            foreach (var subscriber in subscribers.ToArray())
            {
                if (!subscriber.Accepts(type)) continue;
                if (subscriber.Channel.Writer.TryWrite(item)) continue;
                subscriber.Channel.Writer.TryComplete(new SonatryException("subscriber_lag",
                    "Event buffer is full. Read the session snapshot before subscribing again."));
                subscribers.Remove(subscriber);
            }
        }
    }

    public EventSubscription Subscribe(int capacity, long? afterSequence, IReadOnlyCollection<string>? eventTypes = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(capacity, 4096);
        if (eventTypes is not null && (eventTypes.Count > 64 || eventTypes.Any(type => string.IsNullOrWhiteSpace(type) || type.Length > 128)))
            throw new SonatryException("invalid_event_types", "Select up to 64 valid event types.");
        var types = eventTypes?.ToHashSet(StringComparer.Ordinal);
        var channel = Channel.CreateBounded<SessionEvent>(new BoundedChannelOptions(capacity)
        { SingleWriter = true, FullMode = BoundedChannelFullMode.Wait });
        var subscriber = new EventSubscriber(channel, types);
        lock (sync)
        {
            if (afterSequence.HasValue)
            {
                if (afterSequence < 0 || afterSequence > sequence ||
                    (history.Count > 0 && afterSequence < history.Peek().Sequence - 1))
                    throw new SonatryException("event_history_unavailable", "Read a session snapshot to resume events.");
                var replay = history.Where(e => e.Sequence > afterSequence && subscriber.Accepts(e.Type)).ToArray();
                if (replay.Length > capacity)
                    throw new SonatryException("event_history_unavailable", "Replay exceeds subscription buffer; read a snapshot.");
                foreach (var item in replay) channel.Writer.TryWrite(item);
            }
            if (completed) channel.Writer.TryComplete();
            else subscribers.Add(subscriber);
        }
        return new EventSubscription(channel.Reader, () =>
        {
            lock (sync) { subscribers.Remove(subscriber); channel.Writer.TryComplete(); }
        });
    }

    public void Complete()
    {
        lock (sync)
        {
            completed = true;
            foreach (var subscriber in subscribers) subscriber.Channel.Writer.TryComplete();
            subscribers.Clear();
        }
    }
}
