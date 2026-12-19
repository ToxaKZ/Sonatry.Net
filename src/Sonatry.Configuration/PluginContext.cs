namespace Sonatry.Configuration;

public sealed class PluginContext
{
    private readonly HostConfiguration configuration;
    private readonly string directory;
    private readonly PluginCatalog catalog;

    public PluginContext(HostConfiguration configuration, string directory, PluginCatalog catalog)
    {
        this.configuration = ConfigurationStore.Snapshot(configuration);
        this.directory = directory;
        this.catalog = catalog;
    }

    public HostConfiguration Configuration => ConfigurationStore.Snapshot(configuration);
    public string ResolvePath(string value) => Path.GetFullPath(value, directory);
    public void Require(string id, string capability)
    {
        if (!configuration.Plugins.TryGetValue(id, out var instance) || !instance.Enabled ||
            !catalog.Types.TryGetValue(instance.Type, out var type) || !type.Definition.ProvidesCapability(capability))
            throw new SonatryException("plugin_dependency_missing", $"Enabled plugin '{id}' providing '{capability}' is required.");
    }
}
