namespace Sonatry.Presentation;

public sealed class PanelService : IAsyncDisposable
{
    private readonly Dictionary<string, IPanelProvider> providers;
    private readonly Dictionary<PanelReadKey, Task<PanelContent>> pending = [];
    private readonly object sync = new();
    private readonly CancellationTokenSource lifetime = new();
    private readonly CancellationToken lifetimeToken;
    private Task? disposal;
    public PanelService(IEnumerable<IPanelProvider> providers)
    {
        lifetimeToken = lifetime.Token;
        this.providers = providers.ToDictionary(p => p.Definition.Id, StringComparer.Ordinal);
        if (this.providers.Count > 32) throw new SonatryException("panel_limit", "A host supports at most 32 panel extensions.");
    }
    public IReadOnlyList<PanelDefinition> List(string screen) => providers.Values.Select(p => p.Definition)
        .Where(p => p.Screen == screen || p.Screen == "*").OrderBy(p => p.Order).ThenBy(p => p.Id, StringComparer.Ordinal).ToArray();
    public async Task<PanelSnapshot> ReadAsync(string id, PanelContext context, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!providers.TryGetValue(id, out var provider)) throw new SonatryException("not_found", "Panel extension not found.");
        Task<PanelContent> task;
        var key = PanelReadKey.From(id, context);
        lock (sync)
        {
            ObjectDisposedException.ThrowIf(disposal is not null, this);
            if (!pending.TryGetValue(key, out task!))
            {
                if (pending.Count >= 128 || pending.Keys.Count(item => item.Id == id) >= 4)
                    return new(provider.Definition, null, "Too many pending panel reads.");
                var completion = new TaskCompletionSource<PanelContent>(TaskCreationOptions.RunContinuationsAsynchronously);
                task = completion.Task;
                pending.Add(key, task);
                _ = Task.Run(() => ReadCoreAsync(provider, context, key, completion));
            }
        }
        try { return new(provider.Definition, await task.WaitAsync(TimeSpan.FromSeconds(1), cancellationToken)); }
        catch (TimeoutException) { return new(provider.Definition, null, "Panel timed out."); }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { return new(provider.Definition, null, "Panel timed out."); }
        catch (Exception e) when (e is not OperationCanceledException) { return new(provider.Definition, null, e.Message); }
    }
    public Task InvokeAsync(string id, PanelContext context, string actionId, IReadOnlyDictionary<string, string> input, bool confirmed,
        CancellationToken cancellationToken = default)
    {
        if (!providers.TryGetValue(id, out var provider)) throw new SonatryException("not_found", "Panel extension not found.");
        return InvokeCoreAsync();
        async Task InvokeCoreAsync()
        {
            var snapshot = await ReadAsync(id, context, cancellationToken);
            if (snapshot.Error is not null) throw new SonatryException("panel_unavailable", snapshot.Error);
            var action = snapshot.Content?.Actions?.FirstOrDefault(a => a.Id == actionId) ?? throw new SonatryException("not_found", "Panel action not found.");
            if (action.RequiresConfirmation && !confirmed) throw new SonatryException("confirmation_required", "Confirm this panel action in the user interface.");
            await provider.InvokeAsync(context, actionId, input, cancellationToken);
        }
    }

    private async Task ReadCoreAsync(IPanelProvider provider, PanelContext context, PanelReadKey key, TaskCompletionSource<PanelContent> completion)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetimeToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(1));
        try
        {
            var content = await provider.ReadAsync(context, timeout.Token);
            var sources = context.Sources.Concat(context.SelectedSource is { } selected ? [selected] : Array.Empty<SourceReference>()).ToHashSet();
            if (content is null || content.Annotations.Count > 101 || content.Annotations.Any(annotation => annotation is null ||
                !sources.Contains(annotation.Source) || string.IsNullOrWhiteSpace(annotation.Text) || annotation.Text.Length > 4096))
                throw new SonatryException("invalid_panel_content", "Panel annotations must reference the requested segment revisions and contain bounded text.");
            completion.TrySetResult(content);
        }
        catch (OperationCanceledException error) { completion.TrySetCanceled(error.CancellationToken); }
        catch (Exception error)
        {
            completion.TrySetException(error);
            _ = completion.Task.Exception;
        }
        finally { lock (sync) pending.Remove(key); }
    }

    public ValueTask DisposeAsync()
    {
        lock (sync)
        {
            disposal ??= Task.Run(ShutdownAsync);
            return new(disposal);
        }
    }

    private async Task ShutdownAsync()
    {
        try { await lifetime.CancelAsync(); }
        finally
        {
            Task[] reads;
            lock (sync) reads = pending.Values.Cast<Task>().ToArray();
            try { await Task.WhenAll(reads).WaitAsync(TimeSpan.FromSeconds(1)); }
            catch (Exception) { /* A provider ignoring cancellation must not hold host shutdown indefinitely. */ }
            finally { lifetime.Dispose(); }
        }
    }
}
