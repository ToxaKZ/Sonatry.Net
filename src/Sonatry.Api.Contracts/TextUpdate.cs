
namespace Sonatry.Api;

public sealed record TextUpdate(string Text)
{
    public int? ExpectedRevision { get; init; }
}
