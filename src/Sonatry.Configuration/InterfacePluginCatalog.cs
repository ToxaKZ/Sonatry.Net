namespace Sonatry.Configuration;

public sealed class InterfacePluginCatalog<T> where T : class, IInterfacePlugin
{
    private readonly IReadOnlyDictionary<string, Lazy<T>> plugins;
    public IReadOnlyList<string> Ids => plugins.Keys.ToArray();

    public InterfacePluginCatalog(IEnumerable<T> installed, PluginCatalog packages, string kind)
    {
        var entries = new Dictionary<string, Lazy<T>>(StringComparer.Ordinal);
        void Add(string id, Func<T> create)
        {
            if (!ConfigurationStore.ValidId(id) || !entries.TryAdd(id, new(create)))
                throw new SonatryException("duplicate_interface", "Interface IDs must be valid and unique: " + id);
        }
        foreach (var plugin in installed) Add(plugin.Id, () => plugin);
        foreach (var package in packages.Types.Values.Where(package => package.Definition.Roles.Contains(kind, StringComparer.Ordinal)))
            Add(package.Definition.Type, () =>
            {
                var plugin = package.GetCapability<T>()
                    ?? throw new SonatryException("invalid_interface_plugin", "The package does not implement its declared interface: " + package.Definition.Type);
                if (plugin.Id != package.Definition.Type || plugin.InterfaceKind != kind)
                    throw new SonatryException("invalid_interface_plugin", "The interface ID and kind must match its package definition.");
                return plugin;
            });
        plugins = entries;
    }

    public T Get(string id) => plugins.GetValueOrDefault(id)?.Value
        ?? throw new SonatryException("interface_unavailable", "Interface is not installed: " + id);

    public IReadOnlyList<T> Enabled(InterfaceSettings settings) => plugins.Where(pair => settings.IsEnabled(pair.Key)).Select(pair => pair.Value.Value).ToArray();
}
