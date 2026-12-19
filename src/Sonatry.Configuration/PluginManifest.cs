namespace Sonatry.Configuration;

public sealed record PluginManifest(string Version, int ApiVersion, string EntryAssembly, string EntryType, PluginDefinition Definition)
{
    public const int CurrentApiVersion = 3;
    public const string FileName = "plugin.json";
}
