using Sonatry.Configuration;

namespace Sonatry.Net.Host;

internal sealed class DirectoryPlugin(PluginDirectory directory, PluginManifest manifest, string entryPath, string metadata, string fingerprint)
    : IPlugin
{
    public PluginManifest Manifest { get; } = manifest;
    public string EntryPath { get; } = entryPath;
    public PluginDefinition Definition => Manifest.Definition;
    public string BundleFingerprint { get; } = fingerprint;

    private string Metadata { get; } = metadata;

    public bool Matches(DirectoryPlugin other)
        => EntryPath == other.EntryPath && Metadata == other.Metadata && BundleFingerprint == other.BundleFingerprint;

    public T? GetCapability<T>() where T : class => directory.Load(this).GetCapability<T>();
}
