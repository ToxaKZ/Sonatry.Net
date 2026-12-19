using Microsoft.Extensions.DependencyInjection;
using Sonatry.Configuration;

namespace Sonatry.Audio.Wav;

public sealed class WavPlugin : IHostPlugin
{
    public PluginDefinition Definition => WavPluginDefinition.Definition;

    public void Register(IServiceCollection services, string instanceId, PluginInstance instance, PluginContext context)
    {
        services.RegisterNativeModule(instanceId, instance, Definition, ModuleKind.AudioSource);
        services.AddKeyedSingleton<IAudioExcerptProvider, WavExcerptProvider>(instanceId);
    }
}
