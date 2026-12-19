using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Sonatry.Configuration;
using Sonatry.Core;

namespace Sonatry.Net.Host;

public sealed class RecognitionPreviewService(string configurationPath, Func<PluginCatalog> readCatalog)
{
    public const double MaximumDurationSeconds = RecognitionPreviewOptions.MaximumDurationSeconds;
    private readonly SemaphoreSlim gate = new(1, 1);

    public async Task<RecognitionPreviewResult> RunAsync(string path, RecognitionPreviewOptions options, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.ValidateRange();
        if (!await gate.WaitAsync(0, token))
            throw new SonatryException("preview_busy", "Another preview is running. Wait for it or cancel it before starting another.");
        DirectoryInfo? temporary = null;
        try
        {
            var timer = Stopwatch.StartNew();
            var created = DateTimeOffset.UtcNow;
            var config = ConfigurationStore.Snapshot(options.Configuration);
            var catalog = readCatalog();
            catalog.Validate(config);
            if (!config.Profiles.TryGetValue(options.ProfileId, out var selected))
                throw new SonatryException("invalid_profile", "The selected preview profile is not registered.");
            var snapshot = options with
            {
                Configuration = config,
                BaseRevision = options.BaseRevision ?? (File.Exists(configurationPath)
                    ? ConfigurationStore.Revision(ConfigurationStore.Load(configurationPath)) : null)
            };
            var services = HostRuntime.ProcessingServices(config, configurationPath, catalog);
            for (var index = services.Count - 1; index >= 0; index--)
                if (services[index].ServiceType == typeof(IMeetingArchive) || services[index].ServiceType == typeof(IArtifactStore))
                    services.RemoveAt(index);
            ValidateGraphSources(selected, config.FileSourceId, services);
            await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            var excerptProvider = provider.GetKeyedService<IAudioExcerptProvider>(config.FileSourceId)
                ?? throw new SonatryException("preview_source_unavailable", "The selected source does not support file excerpts.");
            temporary = Directory.CreateTempSubdirectory("sonatry-preview-");
            var excerptPath = Path.Combine(temporary.FullName, "excerpt.audio");
            var excerpt = await excerptProvider.CreateAsync(path, excerptPath, snapshot.StartSeconds, snapshot.DurationSeconds, token);
            var host = provider.GetRequiredService<CoreHost>();
            var profile = selected with { Postprocessors = [] };
            var session = host.CreateSession(new("Recognition preview",
                [new("preview", config.FileSourceId, excerptPath, TimeSpan.FromSeconds(excerpt.StartSeconds))], profile));
            session.Start();
            try { await session.Completion.WaitAsync(token); }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                await session.CancelAsync();
                throw;
            }
            return new(Guid.NewGuid(), created, ConfigurationStore.Revision(config), excerpt.AudioHash, snapshot,
                excerpt.DurationSeconds, timer.ElapsedMilliseconds, new(1, session.Snapshot, session.Transcript))
            {
                ExcludedPostprocessors = selected.Postprocessors?.ToArray() ?? []
            };
        }
        finally
        {
            try { if (temporary is not null) temporary.Delete(recursive: true); }
            finally { gate.Release(); }
        }
    }

    private static void ValidateGraphSources(SessionProfile profile, string fileSourceId, IServiceCollection services)
    {
        var native = services.Where(descriptor => descriptor.ServiceType == typeof(ModuleDescriptor))
            .Select(descriptor => descriptor.ImplementationInstance).OfType<ModuleDescriptor>()
            .SelectMany(module => new[] { KeyValuePair.Create(module.Id, module), KeyValuePair.Create(module.PipelineId, module) })
            .GroupBy(pair => pair.Key, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First().Value, StringComparer.Ordinal);
        foreach (var node in profile.Pipeline?.Nodes ?? [])
        {
            native.TryGetValue(node.ModuleId, out var registration);
            if (node.ModuleId.StartsWith("source:", StringComparison.Ordinal) && node.ModuleId != "source:" + fileSourceId ||
                registration is { Kind: ModuleKind.AudioSource } && registration.Id != fileSourceId ||
                registration is { Kind: ModuleKind.Pipeline, Consumes.Count: 0 })
                throw new SonatryException("preview_source_unavailable", "Preview graph roots must read the selected audio excerpt.");
            if (!node.ModuleId.StartsWith("source:", StringComparison.Ordinal) &&
                !node.ModuleId.StartsWith("segmenter:", StringComparison.Ordinal) &&
                !node.ModuleId.StartsWith("recognizer:", StringComparison.Ordinal) &&
                node.ModuleId is not ("$source" or "$segmenter" or "$recognizer") && !native.ContainsKey(node.ModuleId))
                throw new SonatryException("preview_source_unavailable", "The preview graph contains an unregistered module.");
        }
    }
}
