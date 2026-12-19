namespace Sonatry.Net.Host;

public sealed record SegmentOperationInput(Guid SessionId, Guid SegmentId, int TextOffset = 0, int MaxCharacters = 4000);
