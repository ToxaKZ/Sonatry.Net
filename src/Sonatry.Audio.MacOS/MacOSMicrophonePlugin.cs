using Microsoft.Extensions.DependencyInjection;
using Sonatry.Configuration;

namespace Sonatry.Audio.MacOS;

public sealed class MacOSMicrophonePlugin : IHostPlugin
{
    public PluginDefinition Definition => MacOSCapturePluginDefinitions.Microphone;

    public void Register(IServiceCollection services, string instanceId, PluginInstance instance, PluginContext context)
        => MacOSCaptureRegistration.Register(services, instanceId, instance, context, "microphone");
}
