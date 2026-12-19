using Microsoft.Extensions.DependencyInjection;
using Sonatry.Configuration;
using Sonatry.Presentation;

namespace Sonatry.Audio.Meter;

public sealed class AudioMeterPlugin : IHostPlugin
{
    public PluginDefinition Definition => AudioMeterPluginDefinition.Definition;

    public void Register(IServiceCollection services, string instanceId, PluginInstance instance, PluginContext context)
    {
        services.AddSingleton<ISessionRequestTransform>(new MeterPipelineTransform(instanceId, instance.GetString("sourceId", "wav")));
        services.AddSingleton<ISessionObserver>(provider => new NativeMeterObserver(instanceId, provider.GetRequiredKeyedService<AudioMeterStore>(instanceId)));
        services.AddKeyedSingleton<AudioMeterStore>(instanceId, (_, _) => new());
        services.AddKeyedTransient<IAudioExcerptProvider>(instanceId, (provider, _) =>
            provider.GetKeyedService<IAudioExcerptProvider>(instance.GetString("sourceId", "wav"))
                ?? throw new SonatryException("preview_source_unavailable", "The wrapped source does not support file excerpts."));
        services.RegisterNativeModule(instanceId, instance, Definition, ModuleKind.Pipeline);
        services.AddSingleton<IPanelProvider>(provider => new AudioMeterPanel(instanceId + ".meter", provider.GetRequiredKeyedService<AudioMeterStore>(instanceId)));
    }
}
