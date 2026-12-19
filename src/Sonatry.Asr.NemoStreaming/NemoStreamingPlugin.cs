using Microsoft.Extensions.DependencyInjection;
using Sonatry.Configuration;

namespace Sonatry.Asr.NemoStreaming;

public sealed class NemoStreamingPlugin : IHostPlugin
{
    public PluginDefinition Definition => NemoStreamingPluginDefinition.Definition;

    public void Register(IServiceCollection services, string instanceId, PluginInstance instance, PluginContext context)
    {
        var module = services.RegisterNativeModule(instanceId, instance, Definition, ModuleKind.SpeechRecognizer,
            [new("audio.frame", "audio.frame.v1")], [new("transcript.segment", "transcript.segment.v1")]);
        if (string.IsNullOrWhiteSpace(module.Settings["libraryPath"]?.GetValue<string>()) &&
            NativeRuntimeLibrary.FindBundled("sherpa-onnx-c-api", typeof(NemoStreamingPlugin).Assembly.Location) is { } library)
            module.Settings["libraryPath"] = library;
    }
}
