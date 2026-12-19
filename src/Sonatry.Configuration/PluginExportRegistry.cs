using Microsoft.Extensions.DependencyInjection;

namespace Sonatry.Configuration;

public sealed class PluginExportRegistry
{
    private readonly object sync = new();
    private readonly Dictionary<(string Kind, string Id), PluginExport> exports = [];

    public IReadOnlyList<PluginExport> List()
    {
        lock (sync) return exports.Values.OrderBy(export => export.OwnerId, StringComparer.Ordinal)
            .ThenBy(export => export.Kind, StringComparer.Ordinal).ThenBy(export => export.Id, StringComparer.Ordinal).ToArray();
    }

    public bool Owns(string ownerId, string kind, string id)
    {
        lock (sync) return exports.TryGetValue((kind, id), out var export) && export.OwnerId == ownerId;
    }

    public void Add(string ownerId, string kind, string id)
    {
        lock (sync)
        {
            var export = new PluginExport(ownerId, kind, id);
            if (exports.TryGetValue((kind, id), out var previous) && previous != export)
                throw new SonatryException("duplicate_plugin_export", $"Export '{kind}/{id}' has more than one owner.");
            exports[(kind, id)] = export;
        }
    }

    internal void Capture(IServiceCollection services, int start, string ownerId)
    {
        for (var index = start; index < services.Count; index++)
        {
            var descriptor = services[index];
            if (descriptor.IsKeyedService)
            {
                if (descriptor.ServiceKey is string key && descriptor.ServiceType.IsInterface)
                    Add(ownerId, descriptor.ServiceType.FullName!, key);
                continue;
            }
            if (descriptor.ImplementationInstance is ModuleDescriptor module)
            {
                services[index] = ServiceDescriptor.Singleton(module with { OwnerId = ownerId });
                Add(ownerId, "module", module.PipelineId);
            }
            if (!typeof(IPluginContribution).IsAssignableFrom(descriptor.ServiceType)) continue;
            if (descriptor.ImplementationInstance is IPluginContribution instance)
            {
                Add(ownerId, instance.ContributionKind, instance.ContributionId);
                if (instance.ContributionKind == "query") Add(ownerId, "operation", "query." + instance.ContributionId);
                continue;
            }
            services[index] = ServiceDescriptor.Describe(descriptor.ServiceType, provider =>
            {
                var value = descriptor.ImplementationFactory is { } create ? create(provider)
                    : ActivatorUtilities.CreateInstance(provider, descriptor.ImplementationType!);
                var contribution = (IPluginContribution)value;
                Add(ownerId, contribution.ContributionKind, contribution.ContributionId);
                if (contribution.ContributionKind == "query") Add(ownerId, "operation", "query." + contribution.ContributionId);
                return value;
            }, descriptor.Lifetime);
        }
    }
}
