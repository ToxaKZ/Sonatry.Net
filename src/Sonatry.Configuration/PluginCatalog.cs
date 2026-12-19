using Microsoft.Extensions.DependencyInjection;

namespace Sonatry.Configuration;

public sealed class PluginCatalog
{
    public IReadOnlyDictionary<string, IPlugin> Types { get; }
    public IReadOnlyList<string> Issues { get; }

    public PluginCatalog(IEnumerable<IPlugin> plugins) : this(plugins, []) { }

    public PluginCatalog(IEnumerable<IPlugin> plugins, IReadOnlyList<string> issues)
    {
        Types = new System.Collections.ObjectModel.ReadOnlyDictionary<string, IPlugin>(
            plugins.ToDictionary(plugin => plugin.Definition.Type, StringComparer.Ordinal));
        Issues = Array.AsReadOnly(issues.ToArray());
        foreach (var plugin in Types.Values)
        {
            var roles = plugin.Definition.Roles;
            if (roles is null || roles.Count is < 1 or > 4 || roles.Any(role => role is not ("host" or "server" or "client" or "tui")) ||
                roles.Distinct(StringComparer.Ordinal).Count() != roles.Count)
                throw new SonatryException("invalid_plugin_roles", "Declare the package roles: host, server, client or tui.");
            var capabilities = plugin.Definition.Capabilities;
            if (capabilities is not null && (capabilities.Count > 32 || capabilities.Any(capability => !ConfigurationStore.ValidId(capability)) ||
                capabilities.Distinct(StringComparer.Ordinal).Count() != capabilities.Count))
                throw new SonatryException("invalid_plugin_capabilities", "Declare up to 32 distinct capability identifiers.");
        }
    }

    public void Validate(HostConfiguration config)
    {
        ConfigurationStore.Validate(config);
        var dependencies = new PluginContext(config, "", this);
        var visiting = new HashSet<string>(); var visited = new HashSet<string>();
        void Visit(string id)
        {
            if (visited.Contains(id) || !config.Plugins.TryGetValue(id, out var instance) || !instance.Enabled || !Types.TryGetValue(instance.Type, out var plugin)) return;
            if (!visiting.Add(id)) throw new SonatryException("plugin_dependency_cycle", "Plugin dependencies contain a cycle at: " + id);
            foreach (var setting in plugin.Definition.Parameters.Where(p => p.Kind.StartsWith("plugin:", StringComparison.Ordinal)))
                Visit(instance.Settings.GetValueOrDefault(setting.Key, setting.Default));
            visiting.Remove(id); visited.Add(id);
        }
        foreach (var id in config.Plugins.Keys) Visit(id);
        foreach (var (id, instance) in config.Plugins.Where(p => p.Value.Enabled))
        {
            if (!Types.TryGetValue(instance.Type, out var plugin)) throw new SonatryException("plugin_unavailable", $"Plugin type '{instance.Type}' is not installed.");
            var unknown = instance.Settings.Keys.Except(plugin.Definition.Parameters.Select(p => p.Key)).FirstOrDefault();
            if (unknown is not null) throw new SonatryException("unknown_plugin_setting", $"Unknown setting '{unknown}' in plugin '{id}'.");
            foreach (var parameter in plugin.Definition.Parameters)
            {
                PluginParameterValidator.Validate(parameter, instance.Settings.GetValueOrDefault(parameter.Key, parameter.Default));
                if (parameter.Kind.StartsWith("plugin:", StringComparison.Ordinal))
                    dependencies.Require(instance.Settings.GetValueOrDefault(parameter.Key, parameter.Default), parameter.Kind[7..]);
            }
        }
    }

    public void RegisterAll(IServiceCollection services, HostConfiguration config, string directory)
    {
        var snapshot = ConfigurationStore.Snapshot(config);
        Validate(snapshot);
        var registry = new PluginExportRegistry();
        services.AddSingleton(registry);
        var context = new PluginContext(snapshot, directory, this);
        foreach (var (id, instance) in snapshot.Plugins.Where(item => item.Value.Enabled))
        {
            var settings = new Dictionary<string, string>(instance.Settings, StringComparer.Ordinal);
            Register(services, registry, id, instance with { Settings = settings }, context);
        }
    }

    public PluginExportRegistry DescribeExports(HostConfiguration config, string directory)
    {
        config = ConfigurationStore.Snapshot(config);
        var services = new ServiceCollection();
        var registry = new PluginExportRegistry();
        var context = new PluginContext(config, directory, this);
        foreach (var (id, instance) in config.Plugins.Where(item => Types.ContainsKey(item.Value.Type)))
            Register(services, registry, id, instance with { Settings = new(instance.Settings, StringComparer.Ordinal) }, context);
        return registry;
    }

    private void Register(IServiceCollection services, PluginExportRegistry registry, string id, PluginInstance instance, PluginContext context)
    {
        if (!Types[instance.Type].Definition.Roles.Contains("host", StringComparer.Ordinal)) return;
        var plugin = Types[instance.Type].GetCapability<IHostPlugin>();
        if (plugin is null) throw new SonatryException("invalid_plugin_registration", "The package declares the host role but does not provide IHostPlugin.");
        var prior = services.ToArray();
        var start = prior.Length;
        try { plugin.Register(services, id, instance, context); }
        catch (Exception error) when (error is not SonatryException)
        { throw new SonatryException("plugin_registration_failed", "Plugin registration failed: " + id, error); }
        if (services.Count < start || prior.Where((descriptor, index) => !ReferenceEquals(descriptor, services[index])).Any())
            throw new SonatryException("invalid_plugin_registration", "A plugin cannot remove or replace earlier registrations.");
        registry.Capture(services, start, id);
    }
}
