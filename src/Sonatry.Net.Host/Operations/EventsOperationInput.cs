namespace Sonatry.Net.Host;

public sealed record EventsOperationInput(Guid SessionId, long After = 0);
