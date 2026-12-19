using System.Text.Json;
using Sonatry.Application;

namespace Sonatry.Net.Host;

/// One shared set of built-in application operations plus the current host's plugins.
public sealed class HostOperationCatalog
{
    private readonly HostControlService control;
    private readonly OperationCatalog builtIns;

    internal HostOperationCatalog(HostControlService control, HostOperations operations)
    {
        this.control = control;
        var builder = new HostOperationBuilder();
        HostSessionOperations.Register(builder, operations);
        HostConfigurationOperations.Register(builder, operations);
        HostMeetingOperations.Register(builder, operations);
        HostPresentationOperations.Register(builder, operations);
        builtIns = new(builder.Handlers);
    }
    public IReadOnlyList<OperationDefinition> List(IReadOnlyList<string> permissions)
    {
        var registered = control.Use(runtime => runtime.Operations.List(permissions));
        RejectConflicts(control.Use(runtime => runtime.Operations.List(["read", "control", "configure"])));
        return builtIns.List(permissions).Concat(registered).OrderBy(definition => definition.Category, StringComparer.Ordinal)
            .ThenBy(definition => definition.Id, StringComparer.Ordinal).ToArray();
    }
    public async Task<JsonElement> InvokeAsync(string id, OperationInvocation invocation,
        IReadOnlyList<string>? permissions = null, string name = "embedded", CancellationToken token = default)
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(token, control.Lifetime);
        token = lifetime.Token;
        permissions ??= ["read", "control", "configure"];
        RejectConflicts(control.Use(runtime => runtime.Operations.List(["read", "control", "configure"])));
        if (builtIns.Contains(id)) return await builtIns.InvokeAsync(id, invocation,
            new(permissions, invocation.Confirmed, control.Use(runtime => runtime.Services)) { Name = name }, token);
        return await control.UseAsync(async runtime => await runtime.Operations.InvokeAsync(id, invocation,
            new(permissions, invocation.Confirmed, runtime.Services) { Name = name }, token));
    }
    private void RejectConflicts(IEnumerable<OperationDefinition> definitions)
    {
        if (definitions.Any(definition => builtIns.Contains(definition.Id)))
            throw new SonatryException("duplicate_operation", "A plugin operation conflicts with a built-in operation ID.");
    }
}
