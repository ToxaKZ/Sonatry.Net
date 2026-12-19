using System.Globalization;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;

namespace Sonatry.Configuration;

public static class NativePluginRegistration
{
    public static NativeModuleRegistration RegisterNativeModule(this IServiceCollection services, string id, PluginInstance instance,
        PluginDefinition definition, ModuleKind kind, IReadOnlyList<ProcessingPort>? consumes = null,
        IReadOnlyList<ProcessingPort>? produces = null)
    {
        var settings = new JsonObject();
        foreach (var parameter in definition.Parameters)
        {
            var value = instance.Settings.GetValueOrDefault(parameter.Key, parameter.Default);
            settings[parameter.Key] = parameter.Kind switch
            {
                "boolean" => JsonValue.Create(bool.Parse(value)),
                "integer" => JsonValue.Create(long.Parse(value, CultureInfo.InvariantCulture)),
                "decimal" => JsonValue.Create(double.Parse(value, CultureInfo.InvariantCulture)),
                "json" => JsonNode.Parse(value),
                _ => JsonValue.Create(value)
            };
        }
        var module = new NativeModuleRegistration(id, instance.Type, settings);
        services.AddSingleton(module);
        services.AddSingleton(new ModuleDescriptor(id, kind) { Consumes = consumes, Produces = produces });
        return module;
    }
}
