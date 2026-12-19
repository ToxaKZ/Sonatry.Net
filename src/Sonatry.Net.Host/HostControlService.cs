using System.Text.Json;
using Sonatry.Api;
using Sonatry.Application;
using Sonatry.Configuration;
using Sonatry.Core;

namespace Sonatry.Net.Host;

/// Owns one embedded runtime and the common application control boundary.
public sealed class HostControlService : IAsyncDisposable
{
    private readonly object sync = new();
    private readonly Func<HostConfiguration, HostRuntime> reloadFactory;
    private readonly Dictionary<Guid, string> localInputs = [];
    private readonly HashSet<Task> pending = [];
    private readonly CancellationTokenSource shutdown = new();
    private HostRuntime runtime;
    private BackgroundJobService? jobs;
    private bool ownsJobs = true;
    private HostCommandLedger? commands;
    private bool reloading;
    private int activeOperations;
    private Task<ConfigurationSnapshot>? reload;
    private Task? disposal;
    public Guid Id { get; } = Guid.NewGuid();
    public CancellationToken Lifetime => shutdown.Token;
    public ConfigurationService Settings { get; }
    public RecognitionPreviewService Preview { get; }
    public HostControlOptions Options { get; }
    public HostOperations Actions { get; }
    public HostOperationCatalog Operations { get; }
    public InterfaceSettings ActiveInterfaces => Options.ActiveInterfaces?.Invoke() ?? new(false, false, false, false, false);
    public Func<bool>? AdditionalBusy { get; set; }

    public HostControlService(HostRuntime runtime, ConfigurationService settings,
        Func<HostConfiguration, HostRuntime> reloadFactory, HostControlOptions? options = null)
    {
        this.runtime = runtime; Settings = settings; this.reloadFactory = reloadFactory; Options = options ?? new();
        Preview = new(settings.Path, settings.ReadCatalog);
        Actions = new(this); Operations = new(this, Actions);
    }

    public BackgroundJobService Jobs
    {
        get { lock (sync) { EnsureAvailable(); _ = runtime.Sessions; return jobs ??= new(FileJobStore.ForConfiguration(Settings.Path), Options.MapJobFailure); } }
    }
    public HostCommandLedger Commands { get { lock (sync) { EnsureAvailable(); return commands ??= new(Settings.Path); } } }
    public void UseJobs(BackgroundJobService service)
    {
        lock (sync)
        {
            EnsureAvailable();
            if (ReferenceEquals(jobs, service)) return;
            if (jobs is not null) throw new SonatryException("configuration_busy", "The host already owns a job service.");
            jobs = service; ownsJobs = false;
        }
    }
    public void UseCommands(HostCommandLedger ledger)
    {
        lock (sync)
        {
            EnsureAvailable();
            if (commands is not null && !ReferenceEquals(commands, ledger)) throw new SonatryException("configuration_busy", "The host already owns a command ledger.");
            commands = ledger;
        }
    }
    public Guid RegisterInput(string path)
    {
        lock (sync)
        {
            EnsureAvailable();
            if (Options.ResolveImport is not null) throw new SonatryException("unsupported", "This host accepts managed imports through its transport adapter.");
            path = Path.GetFullPath(path);
            if (!File.Exists(path)) throw new SonatryException("not_found", "Selected input file was not found.");
            foreach (var (inputId, registeredPath) in localInputs)
                if (registeredPath == path) return inputId;
            if (localInputs.Count >= 1024) throw new SonatryException("import_quota", "The host input registry reached 1024 files.");
            var id = Guid.NewGuid(); localInputs.Add(id, path); return id;
        }
    }
    internal string ResolveInput(Guid id)
    {
        lock (sync) return Options.ResolveImport?.Invoke(id) ?? localInputs.GetValueOrDefault(id)
            ?? throw new SonatryException("not_found", "Register or upload an input file first.");
    }
    public T Use<T>(Func<HostRuntime, T> operation)
    {
        lock (sync)
        {
            EnsureAvailable();
            return operation(runtime);
        }
    }
    public async Task<T> UseAsync<T>(Func<HostRuntime, Task<T>> operation)
    {
        Task<T> task;
        lock (sync)
        {
            EnsureAvailable();
            activeOperations++;
            try { task = operation(runtime); pending.Add(task); }
            catch { activeOperations--; throw; }
        }
        try { return await task; }
        finally { lock (sync) { activeOperations--; pending.Remove(task); } }
    }
    public bool Busy()
    {
        lock (sync) return activeOperations > 0 || jobs?.Busy == true || AdditionalBusy?.Invoke() == true ||
            runtime.Host.ListSessions().Any(session => !CallSession.IsTerminal(session.State) || session.Profile.Postprocessors?.Count > 0 &&
                runtime.Postprocessing.States(session.Id).Any(processor => processor.Status == "running"));
    }
    public ConfigurationSnapshot Configuration()
    {
        lock (sync)
        {
            EnsureAvailable();
            return ReadConfiguration();
        }
    }
    private ConfigurationSnapshot ReadConfiguration()
    {
        var saved = Settings.Load(); var catalog = Settings.ReadCatalog();
        return new(saved with { Interfaces = InterfaceSettings.From(saved).Include(Options.AvailableInterfaces) }, catalog.Types.Values.Select(plugin => plugin.Definition).ToArray(),
            JsonSerializer.Serialize(saved with { Interfaces = null }, ConfigurationStore.JsonOptions) != JsonSerializer.Serialize(runtime.Configuration with { Interfaces = null }, ConfigurationStore.JsonOptions))
        { PluginIssues = catalog.Issues, ActiveInterfaces = ActiveInterfaces, Revision = ConfigurationStore.Revision(saved) };
    }
    public void SaveConfiguration(HostConfiguration config, string? expectedRevision)
    {
        lock (sync)
        {
            EnsureAvailable();
            if (string.IsNullOrWhiteSpace(expectedRevision)) throw new SonatryException("revision_conflict", "Read the configuration revision before replacing it.");
            Settings.SaveDraft(config, expectedRevision); Options.ConfigurationChanged?.Invoke(config);
        }
    }
    public void Mutate(ConfigurationMutation mutation)
    {
        lock (sync)
        {
            EnsureAvailable();
            string Required(string? value) => value ?? throw new ArgumentException("Mutation field is required.");
            switch (mutation.Operation)
            {
                case "addPlugin": Settings.AddPlugin(Required(mutation.Id), Required(mutation.Type)); break;
                case "setPlugin": Settings.SetPlugin(Required(mutation.Id), Required(mutation.Key), Required(mutation.Value)); break;
                case "enablePlugin": Settings.EnablePlugin(Required(mutation.Id), mutation.Enabled ?? throw new ArgumentException("Enabled is required.")); break;
                case "enableInterface": Settings.SaveInterfaces((Settings.Load().Interfaces ?? ActiveInterfaces).SetEnabled(Required(mutation.Key), mutation.Enabled ?? throw new ArgumentException("Enabled is required."))); break;
                case "removePlugin": Settings.RemovePlugin(Required(mutation.Id)); break;
                case "addProfile": Settings.AddProfile(Required(mutation.Id)); break;
                case "setProfile": Settings.SetProfile(Required(mutation.Id), Required(mutation.Key), Required(mutation.Value)); break;
                case "setHost": Settings.SetHost(Required(mutation.Key), Required(mutation.Value)); break;
                default: throw new ArgumentException("Unknown configuration mutation.");
            }
            Options.ConfigurationChanged?.Invoke(Settings.Load());
        }
    }
    public Task<ConfigurationSnapshot> ReloadAsync()
    {
        lock (sync)
        {
            ObjectDisposedException.ThrowIf(disposal is not null, this);
            if (reloading || Busy()) throw new SonatryException("host_busy", "Stop sessions and wait for postprocessing/jobs before reloading plugins.");
            var replacement = reloadFactory(Settings.Load()); var previous = runtime; reloading = true;
            reload = Task.Run(() => ReloadRuntimeAsync(previous, replacement));
            return reload;
        }
    }
    private async Task<ConfigurationSnapshot> ReloadRuntimeAsync(HostRuntime previous, HostRuntime replacement)
    {
        try { await previous.DisposeAsync(); }
        finally { lock (sync) { runtime = replacement; reloading = false; reload = null; } }
        lock (sync) return ReadConfiguration();
    }
    public ValueTask DisposeAsync()
    {
        lock (sync) { disposal ??= Task.Run(ShutdownAsync); return new(disposal); }
    }
    private async Task ShutdownAsync()
    {
        try
        {
            try { await shutdown.CancelAsync(); }
            finally
            {
                // A reload owns the replacement until it publishes it, including when the window closes meanwhile.
                try { if (reload is { } transition) await transition; }
                finally { if (ownsJobs && jobs is not null) await jobs.DisposeAsync(); }
            }
        }
        finally
        {
            // Canceled handlers may still need the archive and other services for cleanup.
            Task[] operations;
            lock (sync) operations = pending.ToArray();
            try { await Task.WhenAll(operations).WaitAsync(TimeSpan.FromSeconds(5)); }
            catch (Exception) { /* Individual callers observe their operation failures; shutdown still releases ownership. */ }
            finally
            {
                try { await runtime.DisposeAsync(); }
                finally { shutdown.Dispose(); }
            }
        }
    }
    private void EnsureAvailable()
    {
        ObjectDisposedException.ThrowIf(disposal is not null, this);
        if (reloading) throw new SonatryException("host_reloading", "Host configuration is being reloaded.");
    }
}
