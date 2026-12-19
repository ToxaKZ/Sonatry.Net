using System.Globalization;

namespace Sonatry.Configuration;

public sealed class ConfigurationService(string path, Func<PluginCatalog> readCatalog)
{
    public ConfigurationService(string path, PluginCatalog catalog) : this(path, () => catalog) { }

    public string Path { get; } = System.IO.Path.GetFullPath(path);
    public HostConfiguration Load() => ConfigurationStore.Load(Path);
    public PluginCatalog ReadCatalog() => readCatalog();

    public void SaveDraft(HostConfiguration configuration, string expectedRevision)
    {
        var snapshot = ConfigurationStore.Snapshot(configuration);
        ReadCatalog().Validate(snapshot);
        ConfigurationStore.SaveChecked(Path, snapshot, expectedRevision);
    }

    public void SavePreview(RecognitionPreviewResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        result.ValidateForSave();
        SaveDraft(result.Options.Configuration, result.Options.BaseRevision!);
    }

    public void SaveInterfaces(InterfaceSettings interfaces) => ConfigurationStore.Save(Path, Load() with { Interfaces = interfaces });

    public void SetInterfaceEnabled(string id, bool enabled)
    {
        var configuration = Load();
        var interfaces = InterfaceSettings.From(configuration).SetEnabled(id, enabled);
        ConfigurationStore.Save(Path, configuration with { Interfaces = interfaces });
    }
    public void Initialize(HostConfiguration defaults)
    {
        if (File.Exists(Path)) throw new SonatryException("config_exists", "Configuration already exists; it was not overwritten.");
        ConfigurationStore.Save(Path, defaults);
    }
    public object ListPlugins()
    {
        var config = Load();
        var types = ReadCatalog().Types;
        return config.Plugins.Select(p => new { Id = p.Key, p.Value.Type, p.Value.Enabled,
            Available = types.ContainsKey(p.Value.Type), p.Value.Settings,
            Definition = types.GetValueOrDefault(p.Value.Type)?.Definition }).ToArray();
    }
    public void AddPlugin(string id, string type)
    {
        if (!ConfigurationStore.ValidId(id) || !ReadCatalog().Types.TryGetValue(type, out var plugin) || !plugin.Definition.Roles.Contains("host", StringComparer.Ordinal))
            throw new SonatryException("invalid_plugin", "Choose an installed plugin type and valid instance ID.");
        var config = Load();
        if (!config.Plugins.TryAdd(id, new(type, false, plugin.Definition.Parameters.ToDictionary(p => p.Key, p => p.Default))))
            throw new SonatryException("plugin_exists", "Plugin instance already exists.");
        ConfigurationStore.Save(Path, config);
    }
    public void SetPlugin(string id, string key, string value)
    {
        var config = Load(); var instance = Get(config, id);
        var parameter = ReadCatalog().Types.GetValueOrDefault(instance.Type)?.Definition.Parameters.FirstOrDefault(p => p.Key == key)
            ?? throw new SonatryException("unknown_plugin_setting", "Unknown plugin setting.");
        PluginParameterValidator.Validate(parameter, value);
        instance.Settings[key] = value;
        ConfigurationStore.Save(Path, config);
    }
    public void EnablePlugin(string id, bool enabled)
    {
        var config = Load(); var instance = Get(config, id);
        if (enabled && !ReadCatalog().Types.ContainsKey(instance.Type)) throw new SonatryException("plugin_unavailable", "Plugin type is not installed.");
        config.Plugins[id] = instance with { Enabled = enabled }; ConfigurationStore.Save(Path, config);
    }
    public void RemovePlugin(string id)
    {
        var config = Load(); _ = Get(config, id);
        var catalog = ReadCatalog();
        var types = catalog.Types;
        var exports = catalog.DescribeExports(config, System.IO.Path.GetDirectoryName(Path)!);
        bool Module(ModuleKind kind, string moduleId) => exports.Owns(id, "module", new ModuleDescriptor(moduleId, kind).PipelineId);
        bool Node(SessionProfile profile, PipelineNode node) => node.ModuleId switch
        {
            "$source" => Module(ModuleKind.AudioSource, config.FileSourceId),
            "$segmenter" => Module(ModuleKind.SpeechSegmenter, profile.SegmenterId),
            "$recognizer" => Module(ModuleKind.SpeechRecognizer, profile.RecognizerId),
            _ => exports.Owns(id, "module", node.ModuleId)
        };
        if (new[] { config.ArchiveId, config.SelectedArtifactStoreId, config.AnalysisId, config.FileSourceId }.Contains(id) ||
            exports.Owns(id, typeof(IMeetingArchive).FullName!, config.ArchiveId) ||
            exports.Owns(id, typeof(IArtifactStore).FullName!, config.SelectedArtifactStoreId) ||
            exports.Owns(id, typeof(IMeetingAnalyzer).FullName!, config.AnalysisId) ||
            Module(ModuleKind.AudioSource, config.FileSourceId) ||
            config.Profiles.Values.Any(p => Module(ModuleKind.SpeechRecognizer, p.RecognizerId) || Module(ModuleKind.SpeechSegmenter, p.SegmenterId) ||
                p.Postprocessors?.Any(processor => processor == id || exports.Owns(id, typeof(ISegmentPostprocessor).FullName!, processor)) == true ||
                p.Pipeline?.Nodes.Any(node => Node(p, node)) == true) ||
            config.Plugins.Any(p => p.Key != id && types.TryGetValue(p.Value.Type, out var plugin) &&
                plugin.Definition.Parameters.Any(k => k.Kind.StartsWith("plugin:", StringComparison.Ordinal) && p.Value.Settings.GetValueOrDefault(k.Key, k.Default) == id)))
            throw new SonatryException("plugin_in_use", "Update plugin/profile references before removing this instance.");
        config.Plugins.Remove(id); ConfigurationStore.Save(Path, config);
    }
    public void AddProfile(string id)
    {
        var config = Load();
        if (!ConfigurationStore.ValidId(id) || !config.Profiles.TryAdd(id, config.Profiles[config.ActiveProfile] with { Id = id }))
            throw new SonatryException("invalid_profile", "Profile ID is invalid or already exists.");
        ConfigurationStore.Save(Path, config);
    }
    public void SetProfile(string id, string key, string value)
    {
        var config = Load();
        if (!config.Profiles.TryGetValue(id, out var profile)) throw new SonatryException("not_found", "Profile not found.");
        profile = key switch
        {
            "recognizerId" => profile with { RecognizerId = value }, "segmenterId" => profile with { SegmenterId = value },
            "language" => profile with { Language = value }, "chunkSeconds" => profile with { ChunkSeconds = int.Parse(value, CultureInfo.InvariantCulture) },
            "audioQueueCapacity" => profile with { AudioQueueCapacity = int.Parse(value, CultureInfo.InvariantCulture) },
            "postprocessors" => profile with { Postprocessors = value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) },
            "pipeline" => profile with { Pipeline = System.Text.Json.JsonSerializer.Deserialize<PipelineDefinition>(value, ConfigurationStore.JsonOptions) },
            _ => throw new SonatryException("unknown_profile_setting", "Settings: recognizerId, segmenterId, language, chunkSeconds, audioQueueCapacity, postprocessors, pipeline.")
        };
        if (profile.ChunkSeconds is < 1 or > 30 || profile.AudioQueueCapacity is < 1 or > 16 ||
            string.IsNullOrWhiteSpace(profile.Language) || profile.Language.Length > 16)
            throw new SonatryException("invalid_profile", "Invalid profile limits/language.");
        config.Profiles[id] = profile; ConfigurationStore.Save(Path, config);
    }
    public void SetHost(string key, string value)
    {
        var config = Load();
        config = key switch
        {
            "activeProfile" when config.Profiles.ContainsKey(value) => config with { ActiveProfile = value },
            "archiveId" => config with { ArchiveId = value }, "analysisId" => config with { AnalysisId = value },
            "artifactStoreId" => config with { ArtifactStoreId = value },
            "fileSourceId" => config with { FileSourceId = value }, "scopeId" => config with { ScopeId = value },
            _ => throw new SonatryException("unknown_host_setting", "Settings: activeProfile, archiveId, artifactStoreId, analysisId, fileSourceId, scopeId.")
        };
        ConfigurationStore.Save(Path, config);
    }
    private static PluginInstance Get(HostConfiguration config, string id)
        => config.Plugins.GetValueOrDefault(id) ?? throw new SonatryException("not_found", "Plugin instance not found.");
}
