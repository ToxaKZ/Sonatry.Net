using System.Text.Json;

namespace Sonatry.Application;

public sealed class JsonOperation<TInput, TOutput> : IOperationHandler
{
    private readonly Func<TInput, OperationContext, CancellationToken, ValueTask<TOutput>> invoke;
    public OperationDefinition Definition { get; }

    public JsonOperation(string id, string title, string description, string category, IReadOnlyList<string> permissions,
        Func<TInput, OperationContext, CancellationToken, ValueTask<TOutput>> invoke,
        bool requiresConfirmation = false, bool sensitiveInput = false, bool longRunning = false, string? revisionField = null,
        IReadOnlyList<OperationAlias>? aliases = null)
    {
        this.invoke = invoke;
        Definition = new(id, 1, title, description, category, OperationJson.Schema<TInput>(nonNullable: true), OperationJson.Schema<TOutput>(),
            permissions, requiresConfirmation, sensitiveInput, longRunning, revisionField)
        { Aliases = aliases?.ToArray() ?? [] };
    }

    public async ValueTask<JsonElement> InvokeAsync(JsonElement input, OperationContext context, CancellationToken cancellationToken)
    {
        var value = input.Deserialize<TInput>(OperationJson.Options);
        if (value is null) throw new SonatryException("invalid_request", "Operation input cannot be null.");
        var result = await invoke(value, context, cancellationToken);
        return JsonSerializer.SerializeToElement(result, OperationJson.Options);
    }
}
