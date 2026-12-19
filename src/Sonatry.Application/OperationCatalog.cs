using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Sonatry.Application;

public sealed class OperationCatalog
{
    public const int MaximumJsonBytes = 1024 * 1024;
    private readonly IReadOnlyDictionary<string, IOperationHandler> handlers;

    public OperationCatalog(IEnumerable<IOperationHandler> operations, IEnumerable<ISessionQuery>? legacyQueries = null)
    {
        var registered = new Dictionary<string, IOperationHandler>(StringComparer.Ordinal);
        var aliases = new HashSet<(string, string)>();
        foreach (var operation in operations.Concat((legacyQueries ?? []).Select(query => new LegacySessionQueryOperation(query))))
        {
            var definition = operation.Definition;
            if (!Regex.IsMatch(definition.Id, "^[A-Za-z][A-Za-z0-9_.-]{0,95}$", RegexOptions.CultureInvariant) || definition.Version < 1 ||
                definition.Permissions.Count == 0 || definition.Permissions.Any(p => p is not ("read" or "control" or "configure")))
                throw new SonatryException("invalid_operation", "Operation ID, version or permissions are invalid.");
            if (!registered.TryAdd(definition.Id, operation))
                throw new SonatryException("duplicate_operation", "Operation ID is already registered: " + definition.Id);
            if (definition.Aliases is null || definition.Aliases.Count > 16 || definition.Aliases.Any(alias => alias is null ||
                alias.Kind is not ("query" or "cli" or "mcp") || string.IsNullOrWhiteSpace(alias.Name) ||
                !Regex.IsMatch(alias.Name, "^[A-Za-z][A-Za-z0-9_.-]{0,63}$", RegexOptions.CultureInvariant) ||
                !aliases.Add((alias.Kind, alias.Name))) ||
                definition.Aliases.Count > 0 && (definition.Permissions.Any(permission => permission != "read") ||
                    definition.RequiresConfirmation || definition.SensitiveInput))
                throw new SonatryException("invalid_session_query", "Query aliases must be unique names for read-only operations.");
        }
        handlers = registered;
    }

    public IReadOnlyList<OperationDefinition> List(IReadOnlyList<string> permissions)
        => handlers.Values.Select(h => h.Definition).Where(d => d.Permissions.All(permissions.Contains))
            .OrderBy(d => d.Category, StringComparer.Ordinal).ThenBy(d => d.Id, StringComparer.Ordinal).ToArray();

    public bool Contains(string id) => handlers.ContainsKey(id);

    public async ValueTask<JsonElement> InvokeAsync(string id, OperationInvocation invocation, OperationContext context,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!handlers.TryGetValue(id, out var handler)) throw new SonatryException("not_found", "Operation is unavailable: " + id);
        if (!handler.Definition.Permissions.All(context.Permissions.Contains))
            throw new SonatryException("forbidden", "This client lacks permission for the operation.");
        if (handler.Definition.RequiresConfirmation && !invocation.Confirmed)
            throw new SonatryException("confirmation_required", "Confirm this operation explicitly before invoking it.");
        if (invocation.Input.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null ||
            Encoding.UTF8.GetByteCount(invocation.Input.GetRawText()) > MaximumJsonBytes)
            throw new SonatryException("invalid_request", "Provide operation input of at most 1 MiB.");
        var result = await handler.InvokeAsync(invocation.Input, context with { Confirmed = invocation.Confirmed }, cancellationToken);
        if (result.ValueKind == JsonValueKind.Undefined || Encoding.UTF8.GetByteCount(result.GetRawText()) > MaximumJsonBytes)
            throw new SonatryException("response_limit", "Operation output exceeds 1 MiB; use paging or a download artifact.");
        return result;
    }
}
