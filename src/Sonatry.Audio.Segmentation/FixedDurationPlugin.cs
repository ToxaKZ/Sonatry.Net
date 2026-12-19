using Microsoft.Extensions.DependencyInjection;
using Sonatry.Configuration;

namespace Sonatry.Audio.Segmentation;

public sealed class FixedDurationPlugin : IHostPlugin
{
    public PluginDefinition Definition => FixedDurationPluginDefinition.Definition;

    public void Register(IServiceCollection services, string instanceId, PluginInstance instance, PluginContext context)
    {
        services.RegisterNativeModule(instanceId, instance, Definition, ModuleKind.SpeechSegmenter);
    }
}
