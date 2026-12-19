using System.Text.Json;

namespace Sonatry.Application;

internal sealed class LegacySessionQueryOperation : IOperationHandler
{
    private readonly JsonOperation<SessionQueryInput, JsonElement> operation;
    public OperationDefinition Definition => operation.Definition;

    public LegacySessionQueryOperation(ISessionQuery query)
    {
        var definition = query.Definition;
        if (string.IsNullOrWhiteSpace(definition.Description) || definition.Description.Length > 500)
            throw new SonatryException("invalid_session_query", "A session query needs a description of at most 500 characters.");
        var aliases = new List<OperationAlias> { new("query", definition.Id) };
        if (definition.CliCommand is { } command) aliases.Add(new("cli", command));
        if (definition.McpTool is { } tool) aliases.Add(new("mcp", tool));
        operation = new("query." + definition.Id, definition.Id, definition.Description, "plugins", ["read"],
            (input, _, token) => input.SessionId == Guid.Empty
                ? throw new ArgumentException("Provide a session ID.") : query.ReadAsync(input.SessionId, token), aliases: aliases);
    }

    public ValueTask<JsonElement> InvokeAsync(JsonElement input, OperationContext context, CancellationToken cancellationToken)
        => operation.InvokeAsync(input, context, cancellationToken);
}
