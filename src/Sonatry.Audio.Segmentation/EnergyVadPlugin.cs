using Microsoft.Extensions.DependencyInjection;
using Sonatry.Configuration;

namespace Sonatry.Audio.Segmentation;

public sealed class EnergyVadPlugin : IHostPlugin
{
    public PluginDefinition Definition => EnergyVadPluginDefinition.Definition;

    public void Register(IServiceCollection services, string instanceId, PluginInstance instance, PluginContext context)
    {
        services.RegisterNativeModule(instanceId, instance, Definition, ModuleKind.SpeechSegmenter);
    }
}
