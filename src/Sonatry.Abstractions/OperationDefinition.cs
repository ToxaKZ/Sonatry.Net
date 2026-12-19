using System.Text.Json;

namespace Sonatry;

public sealed record OperationDefinition(string Id, int Version, string Title, string Description, string Category,
    JsonElement InputSchema, JsonElement OutputSchema, IReadOnlyList<string> Permissions,
    bool RequiresConfirmation = false, bool SensitiveInput = false, bool LongRunning = false, string? RevisionField = null)
{
    public IReadOnlyList<OperationAlias> Aliases { get; init; } = [];
}
