using Microsoft.Extensions.DependencyInjection;
using Sonatry.Configuration;

namespace Sonatry.Storage.Sqlite;

public sealed class SqlitePlugin : IHostPlugin
{
    public PluginDefinition Definition => SqlitePluginDefinition.Definition;

    public void Register(IServiceCollection services, string instanceId, PluginInstance instance, PluginContext context)
    {
        var path = context.ResolvePath(instance.GetString("databasePath", "meetings-vnext.db"));
        services.AddKeyedSingleton<SqliteMeetingArchive>(instanceId, (_, _) => new SqliteMeetingArchive(path, context.Configuration.ScopeId));
        services.AddKeyedSingleton<IMeetingArchive>(instanceId, (provider, _) => provider.GetRequiredKeyedService<SqliteMeetingArchive>(instanceId));
        services.AddKeyedSingleton<IArtifactStore>(instanceId, (provider, _) => provider.GetRequiredKeyedService<SqliteMeetingArchive>(instanceId));
        services.AddKeyedSingleton<INotesStore>(instanceId, (provider, _) => provider.GetRequiredKeyedService<SqliteMeetingArchive>(instanceId));
    }
}
