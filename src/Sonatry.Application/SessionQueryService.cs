using System.Text.Json;

namespace Sonatry.Application;

// Compatibility view; execution and validation belong to the operation catalog.
public sealed class SessionQueryService(OperationCatalog operations, IServiceProvider services)
{
    public IReadOnlyList<SessionQueryDefinition> List() => operations.List(["read"])
        .SelectMany(operation => operation.Aliases.Where(alias => alias.Kind == "query").Select(alias => new SessionQueryDefinition(
            alias.Name, operation.Description, operation.Aliases.FirstOrDefault(value => value.Kind == "cli")?.Name,
            operation.Aliases.FirstOrDefault(value => value.Kind == "mcp")?.Name))).ToArray();

    public ValueTask<JsonElement> ReadAsync(string id, Guid sessionId, CancellationToken cancellationToken = default)
    {
        if (sessionId == Guid.Empty) throw new ArgumentException("Provide a session ID.", nameof(sessionId));
        var operation = operations.List(["read"]).FirstOrDefault(operation => operation.Aliases.Any(alias => alias.Kind == "query" && alias.Name == id))
            ?? throw new SonatryException("not_found", "The session query is unavailable.");
        return operations.InvokeAsync(operation.Id, new(JsonSerializer.SerializeToElement(new SessionQueryInput(sessionId), OperationJson.Options)),
            new(["read"], false, services), cancellationToken);
    }
}
