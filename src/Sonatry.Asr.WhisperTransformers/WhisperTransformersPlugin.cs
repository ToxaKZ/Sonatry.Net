using Microsoft.Extensions.DependencyInjection;
using Sonatry.Configuration;

namespace Sonatry.Asr.WhisperTransformers;

public sealed class WhisperTransformersPlugin : IHostPlugin
{
    public PluginDefinition Definition => WhisperTransformersPluginDefinition.Definition;

    public void Register(IServiceCollection services, string instanceId, PluginInstance instance, PluginContext context)
    {
        services.RegisterNativeModule(instanceId, instance, Definition, ModuleKind.SpeechRecognizer);
    }
}
