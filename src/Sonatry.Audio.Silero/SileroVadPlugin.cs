using Microsoft.Extensions.DependencyInjection;
using Sonatry.Configuration;

namespace Sonatry.Audio.Silero;

public sealed class SileroVadPlugin : IHostPlugin
{
    public PluginDefinition Definition => SileroVadPluginDefinition.Definition;

    public void Register(IServiceCollection services, string instanceId, PluginInstance instance, PluginContext context)
    {
        var module = services.RegisterNativeModule(instanceId, instance, Definition, ModuleKind.SpeechSegmenter);
        if (string.IsNullOrWhiteSpace(module.Settings["libraryPath"]?.GetValue<string>()) &&
            NativeRuntimeLibrary.FindBundled("sherpa-onnx-c-api", typeof(SileroVadPlugin).Assembly.Location) is { } library)
            module.Settings["libraryPath"] = library;
    }
}
