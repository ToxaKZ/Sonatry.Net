namespace Sonatry;

public sealed record SessionRequest(string Title, IReadOnlyList<TrackInput> Tracks, SessionProfile Profile);
