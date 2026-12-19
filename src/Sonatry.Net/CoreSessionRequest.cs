namespace Sonatry.Net;

public sealed record CoreSessionRequest(string Title, CoreSessionProfile Profile, IReadOnlyList<CoreTrackInput> Tracks);
