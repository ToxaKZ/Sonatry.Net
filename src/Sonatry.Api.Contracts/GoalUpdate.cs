
namespace Sonatry.Api;

public sealed record GoalUpdate(string Goal, string Status)
{
    public int? ExpectedRevision { get; init; }
}
