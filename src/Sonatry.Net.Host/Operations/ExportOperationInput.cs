namespace Sonatry.Net.Host;

public sealed record ExportOperationInput(Guid SessionId, string Format = "markdown");
