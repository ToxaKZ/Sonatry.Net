using Microsoft.Extensions.DependencyInjection;
using Sonatry.Configuration;

namespace Sonatry.Asr.Qwen3;

public sealed class Qwen3Plugin : IHostPlugin
{
    public PluginDefinition Definition => Qwen3PluginDefinition.Definition;

    public void Register(IServiceCollection services, string instanceId, PluginInstance instance, PluginContext context)
    {
        var module = services.RegisterNativeModule(instanceId, instance, Definition, ModuleKind.SpeechRecognizer);
        if (string.IsNullOrWhiteSpace(module.Settings["libraryPath"]?.GetValue<string>()) &&
            NativeRuntimeLibrary.FindBundled("sherpa-onnx-c-api", typeof(Qwen3Plugin).Assembly.Location) is { } library)
            module.Settings["libraryPath"] = library;
    }
}
