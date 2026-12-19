using System.Text.Json.Serialization;

namespace Sonatry.Net;

public sealed record CoreSessionSnapshot(Guid Id, string Title, CoreSessionState State,
    CoreSessionProfile Profile, IReadOnlyList<CoreTrackInput> Tracks, DateTimeOffset CreatedAt,
    DateTimeOffset? FinishedAt, ulong LastEventSequence, int SegmentCount, CoreFailure? Failure)
{
    [JsonIgnore]
    public bool IsTerminal => State is CoreSessionState.Completed or CoreSessionState.Canceled or CoreSessionState.Failed;
}
