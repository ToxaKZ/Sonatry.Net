using Microsoft.Extensions.DependencyInjection;
using Sonatry.Configuration;

namespace Sonatry.Asr.Parakeet;

public sealed class ParakeetPlugin : IHostPlugin
{
    public PluginDefinition Definition => ParakeetPluginDefinition.Definition;

    public void Register(IServiceCollection services, string instanceId, PluginInstance instance, PluginContext context)
    {
        var module = services.RegisterNativeModule(instanceId, instance, Definition, ModuleKind.SpeechRecognizer);
        if (string.IsNullOrWhiteSpace(module.Settings["libraryPath"]?.GetValue<string>()) &&
            NativeRuntimeLibrary.FindBundled("sherpa-onnx-c-api", typeof(ParakeetPlugin).Assembly.Location) is { } library)
            module.Settings["libraryPath"] = library;
    }
}
