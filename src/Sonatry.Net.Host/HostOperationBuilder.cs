using Sonatry.Application;

namespace Sonatry.Net.Host;

internal sealed class HostOperationBuilder
{
    public List<IOperationHandler> Handlers { get; } = [];

    public void Add<TInput, TOutput>(string id, string title, string category, IReadOnlyList<string> permissions,
        Func<TInput, HostIdentity, TOutput> invoke, bool confirmed = false, bool sensitive = false, string? revisionField = null,
        string? description = null, bool longRunning = false)
        => Handlers.Add(new JsonOperation<TInput, TOutput>(id, title, description ?? title, category, permissions,
            (input, context, _) => ValueTask.FromResult(invoke(input, new(context.Name, context.Permissions))),
            confirmed, sensitive, longRunning, revisionField: revisionField));

    public void AddAsync<TInput, TOutput>(string id, string title, string category, IReadOnlyList<string> permissions,
        Func<TInput, HostIdentity, CancellationToken, Task<TOutput>> invoke, bool confirmed = false, bool longRunning = false,
        string? description = null, string? revisionField = null)
        => Handlers.Add(new JsonOperation<TInput, TOutput>(id, title, description ?? title, category, permissions,
            async (input, context, token) => await invoke(input, new(context.Name, context.Permissions), token),
            requiresConfirmation: confirmed, longRunning: longRunning, revisionField: revisionField));

    public void AddConfirmed<TInput, TOutput>(string id, string title, string category, IReadOnlyList<string> permissions,
        Func<TInput, HostIdentity, bool, TOutput> invoke)
        => Handlers.Add(new JsonOperation<TInput, TOutput>(id, title, title, category, permissions,
            (input, context, _) => ValueTask.FromResult(invoke(input, new(context.Name, context.Permissions), context.Confirmed)),
            requiresConfirmation: true));

    public void AddConfirmedAsync<TInput, TOutput>(string id, string title, string category, IReadOnlyList<string> permissions,
        Func<TInput, HostIdentity, bool, CancellationToken, Task<TOutput>> invoke)
        => Handlers.Add(new JsonOperation<TInput, TOutput>(id, title, title, category, permissions,
            async (input, context, token) => await invoke(input, new(context.Name, context.Permissions), context.Confirmed, token),
            requiresConfirmation: true));
}
