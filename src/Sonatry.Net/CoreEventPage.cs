namespace Sonatry.Net;

public sealed record CoreEventPage(IReadOnlyList<CoreSessionEvent> Events, ulong LastSequence, ulong OldestSequence);
