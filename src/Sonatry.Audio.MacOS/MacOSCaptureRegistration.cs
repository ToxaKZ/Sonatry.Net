using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Sonatry.Configuration;

namespace Sonatry.Audio.MacOS;

internal static class MacOSCaptureRegistration
{
    public static void Register(IServiceCollection services, string instanceId, PluginInstance instance, PluginContext context, string kind)
    {
        var helper = MacOSCaptureHelperPath.Resolve(instance.GetString("helperPath", MacOSCaptureHelperPath.Default), context.ResolvePath("."));
        var definition = new MacOSCaptureDefinition(instanceId, kind, helper, instance.GetInt32("queueCapacity", 32));
        services.AddSingleton(definition);
        var configuration = context.Configuration;
        if (configuration.Plugins.TryGetValue(configuration.ArchiveId, out var archive) && archive.Enabled)
            services.AddSingleton<ISessionRequestTransform>(new CaptureArchiveTransform(instanceId));
        services.AddSingleton<IAudioCaptureProvider>(new MacOSCaptureProvider(definition));
        services.RegisterNativeModule(instanceId, instance with { Settings = new(instance.Settings, StringComparer.Ordinal) { ["helperPath"] = helper } },
            kind == "microphone" ? MacOSCapturePluginDefinitions.Microphone : MacOSCapturePluginDefinitions.System, ModuleKind.AudioSource);
    }
}
