using Microsoft.Extensions.DependencyInjection;
using Sonatry.Application;
using Sonatry.Configuration;
using Sonatry.Core;
using Sonatry.Presentation;
using Sonatry.Net;

namespace Sonatry.Net.Host;

public sealed class HostRuntime : IAsyncDisposable
{
    private readonly ServiceProvider provider;
    private readonly CoreHost host;
    private readonly Func<SessionService?> initializedSessions;
    private readonly Func<IEnumerable<object?>> initializedStorage;
    private readonly HostConfiguration activeConfiguration;
    private readonly object disposalSync = new();
    private Task? disposal;
    public HostConfiguration Configuration => ConfigurationStore.Snapshot(activeConfiguration);
    public CoreHost Host => host;
    public SessionService Sessions => provider.GetRequiredService<SessionService>();
    public AudioCaptureService Capture => provider.GetRequiredService<AudioCaptureService>();
    public ArchiveService Archive => provider.GetRequiredService<ArchiveService>();
    public IArtifactStore Artifacts => provider.GetRequiredService<IArtifactStore>();
    public SegmentPostprocessingObserver Postprocessing => provider.GetRequiredService<SegmentPostprocessingObserver>();
    public NotificationBuffer Notifications => provider.GetRequiredService<NotificationBuffer>();
    public PanelService Panels => provider.GetRequiredService<PanelService>();
    public SessionQueryService Queries => provider.GetRequiredService<SessionQueryService>();
    public CredentialService Credentials => provider.GetRequiredService<CredentialService>();
    public OperationCatalog Operations => provider.GetRequiredService<OperationCatalog>();
    public IServiceProvider Services => provider;
    public PluginExportRegistry Exports => provider.GetRequiredService<PluginExportRegistry>();

    private HostRuntime(ServiceProvider provider, HostConfiguration configuration, CoreHost host,
        Func<SessionService?> initializedSessions, Func<IEnumerable<object?>> initializedStorage)
        => (this.provider, activeConfiguration, this.host, this.initializedSessions, this.initializedStorage) =
            (provider, configuration, host, initializedSessions, initializedStorage);
    public static HostRuntime Create(HostConfiguration configuration, string configPath, PluginCatalog catalog)
        => Create(configuration, configPath, catalog, configureApplicationServices: null);

    public static HostRuntime Create(HostConfiguration configuration, string configPath, PluginCatalog catalog,
        Action<IServiceCollection, HostConfiguration>? configureApplicationServices)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var config = ConfigurationStore.Snapshot(configuration);
        var services = ProcessingServices(config, configPath, catalog);
        SessionService? initializedSessions = null;
        IMeetingArchive? initializedArchive = null;
        IArtifactStore? initializedArtifacts = null;
        bool ArchiveEnabled() => config.Plugins.TryGetValue(config.ArchiveId, out var archive) && archive.Enabled;
        bool ArtifactsEnabled() => config.Plugins.TryGetValue(config.SelectedArtifactStoreId, out var artifacts) && artifacts.Enabled;
        IArtifactStore? OptionalArtifacts(IServiceProvider sp) => ArtifactsEnabled()
            ? initializedArtifacts ??= sp.GetKeyedService<IArtifactStore>(config.SelectedArtifactStoreId) : null;
        services.AddSingleton<IMeetingArchive>(sp => initializedArchive = ArchiveEnabled() ? sp.GetRequiredKeyedService<IMeetingArchive>(config.ArchiveId)
            : throw new SonatryException("archive_unavailable", "The selected archive plugin is disabled or unavailable."));
        services.AddSingleton<IArtifactStore>(sp => initializedArtifacts = ArtifactsEnabled() ? sp.GetRequiredKeyedService<IArtifactStore>(config.SelectedArtifactStoreId)
            : throw new SonatryException("artifact_store_unavailable", "The selected artifact store is disabled or unavailable."));
        services.AddSingleton<ArchiveService>(sp => new(sp.GetRequiredService<IMeetingArchive>(), sp.GetRequiredService<CoreHost>(),
            sp.GetRequiredService<SessionService>(), OptionalArtifacts(sp)));
        if (ArchiveEnabled()) services.AddSingleton<IAudioFrameObserver>(sp => new ArchiveAudioObserver(() => sp.GetRequiredService<IMeetingArchive>()));
        services.AddSingleton<NotificationBuffer>();
        services.AddSingleton<SegmentPostprocessingObserver>(sp => new(id =>
        {
            if (!config.Plugins.TryGetValue(id, out var plugin) || !plugin.Enabled)
                throw new SonatryException("postprocessor_unavailable", $"Postprocessor instance '{id}' is disabled or unavailable.");
            return sp.GetRequiredKeyedService<ISegmentPostprocessor>(id);
        }, sp.GetRequiredService<IArtifactStore>(), config.ScopeId));
        services.AddSingleton<ISessionObserver>(sp => new ConfiguredSegmentObserver(() => sp.GetRequiredService<SegmentPostprocessingObserver>()));
        services.AddSingleton<ISessionObserver>(sp => new RuleObserver(() => sp.GetServices<ITranscriptRule>(), sp.GetRequiredService<NotificationBuffer>()));
        services.AddSingleton<SessionService>(sp => initializedSessions = new(sp.GetRequiredService<CoreHost>(),
            ArchiveEnabled() ? sp.GetRequiredService<IMeetingArchive>() : null, sp.GetServices<ISessionObserver>(),
            OptionalArtifacts(sp)));
        services.AddSingleton<ISessionReader>(sp => sp.GetRequiredService<SessionService>());
        services.AddSingleton<AudioCaptureService>();
        services.AddSingleton<PanelService>();
        services.AddSingleton<SessionQueryService>();
        services.AddSingleton<OperationCatalog>();
        configureApplicationServices?.Invoke(services, ConfigurationStore.Snapshot(config));
        var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        try { return new(provider, config, provider.GetRequiredService<CoreHost>(), () => initializedSessions,
            () => [initializedArchive, initializedArtifacts]); }
        catch { provider.DisposeAsync().AsTask().GetAwaiter().GetResult(); throw; }
    }
    public ValueTask DisposeAsync()
    {
        lock (disposalSync)
        {
            disposal ??= DisposeRuntimeAsync();
            return new(disposal);
        }
    }

    private async Task DisposeRuntimeAsync()
    {
        try { await Host.DisposeAsync(); }
        finally
        {
            try { if (initializedSessions() is { } sessions) await sessions.DisposeAsync(); }
            finally { await DisposeProviderAsync(); }
        }
    }

    private async Task DisposeProviderAsync()
    {
        try { await provider.DisposeAsync(); }
        catch (Exception error)
        {
            // DI stops at the first cleanup failure; storage must still release its ownership lock.
            var failures = new List<Exception> { error };
            foreach (var storage in initializedStorage().OfType<object>().Distinct(ReferenceEqualityComparer.Instance))
            {
                try
                {
                    if (storage is IAsyncDisposable asyncStorage) await asyncStorage.DisposeAsync();
                    else if (storage is IDisposable disposableStorage) disposableStorage.Dispose();
                }
                catch (Exception cleanup) { failures.Add(cleanup); }
            }
            if (failures.Count > 1) throw new AggregateException(failures);
            throw;
        }
    }

    internal static IServiceCollection ProcessingServices(HostConfiguration configuration, string configPath, PluginCatalog catalog)
    {
        var services = new ServiceCollection();
        var credentials = CredentialService.ForConfiguration(configPath);
        services.AddSingleton(credentials);
        services.AddSingleton(credentials.Store);
        services.AddSonatryCore();
        // A provider must not redirect a transcript to another endpoint, even from loopback.
        services.AddSingleton(_ => new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
            { Timeout = Timeout.InfiniteTimeSpan });
        catalog.RegisterAll(services, configuration, Path.GetDirectoryName(Path.GetFullPath(configPath))!);
        var nativeModules = services.Where(descriptor => descriptor.ServiceType == typeof(NativeModuleRegistration))
            .Select(descriptor => descriptor.ImplementationInstance).OfType<NativeModuleRegistration>().ToArray();
        if (nativeModules.GroupBy(module => module.Id, StringComparer.Ordinal).Any(group => group.Count() > 1))
            throw new SonatryException("invalid_modules", "Native module instance IDs must be globally unique.");
        var nativePlugins = nativeModules.ToDictionary(module => module.Id, module => new CorePlugin(module.Type, module.Settings.DeepClone().AsObject()), StringComparer.Ordinal);
        services.AddSingleton(new NativeCoreConfiguration(new EngineConfiguration(nativePlugins,
            BaseDirectory: Path.GetDirectoryName(Path.GetFullPath(configPath)), ModuleLibraries: configuration.NativeModuleLibraries)));
        return services;
    }
}
