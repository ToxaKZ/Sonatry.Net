namespace Sonatry.Api;

public sealed record DownloadReceipt(Guid Id, string FileName, string ContentType, long Length, string Url);
