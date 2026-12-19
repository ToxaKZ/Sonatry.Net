using Microsoft.Extensions.DependencyInjection;

namespace Sonatry.Configuration;

public interface IHostPlugin : IPlugin
{
    void Register(IServiceCollection services, string instanceId, PluginInstance instance, PluginContext context);
}
