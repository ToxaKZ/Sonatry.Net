namespace Sonatry.Data.Net;

public sealed record DataDocumentWrite(DataDocument Document, long ExpectedRevision = 0);
