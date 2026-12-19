namespace Sonatry;

public interface ISessionView
{
    Guid Id { get; }
    Task Completion { get; }
    CancellationToken CancellationToken { get; }
    SessionSnapshot Snapshot { get; }
    IReadOnlyList<TranscriptSegment> Transcript { get; }
    ISessionEventSubscription Subscribe(int capacity = 64, long? afterSequence = null, IReadOnlyCollection<string>? eventTypes = null);
}
