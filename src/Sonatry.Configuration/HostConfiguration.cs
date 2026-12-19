namespace Sonatry.Configuration;

public sealed record HostConfiguration(int SchemaVersion, Dictionary<string, PluginInstance> Plugins,
    Dictionary<string, SessionProfile> Profiles, string ActiveProfile = "local", string ArchiveId = "sqlite",
    string AnalysisId = "meeting-analysis", string ScopeId = "local", string FileSourceId = "wav")
{
    public IReadOnlyList<string>? NativeModuleLibraries { get; init; }
    public InterfaceSettings? Interfaces { get; init; }
    public string? ArtifactStoreId { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public string SelectedArtifactStoreId => ArtifactStoreId ?? ArchiveId;
}
