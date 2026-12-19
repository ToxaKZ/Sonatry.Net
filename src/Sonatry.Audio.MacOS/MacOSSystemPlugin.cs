using Microsoft.Extensions.DependencyInjection;
using Sonatry.Configuration;

namespace Sonatry.Audio.MacOS;

public sealed class MacOSSystemPlugin : IHostPlugin
{
    public PluginDefinition Definition => MacOSCapturePluginDefinitions.System;

    public void Register(IServiceCollection services, string instanceId, PluginInstance instance, PluginContext context)
        => MacOSCaptureRegistration.Register(services, instanceId, instance, context, "system");
}
