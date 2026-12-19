using Sonatry.Configuration;
using Sonatry.Net;

namespace Sonatry.Net.Host;

public static class NativeProcessingCatalog
{
    public static PluginCatalog Include(PluginCatalog installed, HostConfiguration configuration, string configurationPath)
    {
        if (configuration.NativeModuleLibraries is not { Count: > 0 }) return installed;
        try
        {
            using var engine = CoreEngine.Create(new EngineConfiguration(new Dictionary<string, CorePlugin>(),
                BaseDirectory: Path.GetDirectoryName(Path.GetFullPath(configurationPath)), ModuleLibraries: configuration.NativeModuleLibraries));
            var added = engine.Invoke("engine.types").EnumerateArray()
                .Where(type => !installed.Types.ContainsKey(type.GetProperty("id").GetString()!))
                .Select(type => new NativeProcessingPlugin(type)).ToArray();
            return new PluginCatalog([.. installed.Types.Values, .. added], installed.Issues);
        }
        catch (CoreException error)
        {
            return new PluginCatalog(installed.Types.Values, [.. installed.Issues, "Native processing modules: " + error.Code + " · " + error.Message]);
        }
    }
}
