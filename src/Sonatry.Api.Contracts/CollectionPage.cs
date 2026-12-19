
namespace Sonatry.Api;

public sealed record CollectionPage<T>(IReadOnlyList<T> Items, int Offset, int Limit, int? NextOffset);
