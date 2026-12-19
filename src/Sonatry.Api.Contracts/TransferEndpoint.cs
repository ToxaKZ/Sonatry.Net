namespace Sonatry.Api;

public sealed record TransferEndpoint(string Method, string Url, string ContentType, long MaximumBytes, string Description);
