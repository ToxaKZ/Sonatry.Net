using Microsoft.Extensions.DependencyInjection;
using Sonatry.Configuration;

namespace Sonatry.Asr.Whisper;

public sealed class WhisperPlugin : IHostPlugin
{
    public PluginDefinition Definition => WhisperPluginDefinition.Definition;

    public void Register(IServiceCollection services, string instanceId, PluginInstance instance, PluginContext context)
    {
        services.RegisterNativeModule(instanceId, instance, Definition, ModuleKind.SpeechRecognizer);
    }
}
