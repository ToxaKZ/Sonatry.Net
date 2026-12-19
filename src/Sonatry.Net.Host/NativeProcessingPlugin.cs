using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Sonatry.Configuration;

namespace Sonatry.Net.Host;

public sealed class NativeProcessingPlugin : IHostPlugin
{
    private readonly ModuleKind kind;
    private readonly ProcessingPort[] consumes;
    private readonly ProcessingPort[] produces;
    public PluginDefinition Definition { get; }

    public NativeProcessingPlugin(JsonElement metadata)
    {
        kind = metadata.GetProperty("kind").GetString() switch
        {
            "audioSource" => ModuleKind.AudioSource, "speechSegmenter" => ModuleKind.SpeechSegmenter,
            "speechRecognizer" => ModuleKind.SpeechRecognizer, _ => ModuleKind.Pipeline
        };
        var category = kind switch
        {
            ModuleKind.AudioSource => "audio-source", ModuleKind.SpeechSegmenter => "segmenter",
            ModuleKind.SpeechRecognizer => "recognizer", _ => "pipeline"
        };
        var schema = metadata.GetProperty("parameters");
        var parameters = schema.TryGetProperty("properties", out var properties)
            ? properties.EnumerateObject().Select(Parameter).ToArray() : [];
        Definition = new(metadata.GetProperty("id").GetString()!, category, metadata.GetProperty("description").GetString()!, parameters);
        consumes = Ports(metadata.GetProperty("consumes"));
        produces = Ports(metadata.GetProperty("produces"));
    }
    public void Register(IServiceCollection services, string instanceId, PluginInstance instance, PluginContext context)
        => services.RegisterNativeModule(instanceId, instance, Definition, kind, consumes, produces);

    private static ProcessingPort[] Ports(JsonElement ports) => ports.EnumerateArray()
        .Select(port => new ProcessingPort(port.GetProperty("name").GetString()!, port.GetProperty("schema").GetString()!)).ToArray();
    private static PluginParameter Parameter(JsonProperty property)
    {
        var value = property.Value;
        var type = value.TryGetProperty("type", out var rawType) ? rawType.GetString() : "string";
        var kind = type switch { "number" => "decimal", "object" or "array" => "json", "integer" => "integer", "boolean" => "boolean", _ => "string" };
        var fallback = kind switch { "decimal" or "integer" => "0", "boolean" => "false", "json" => type == "array" ? "[]" : "{}", _ => "" };
        var initial = value.TryGetProperty("default", out var defaultValue) ? Text(defaultValue) : fallback;
        return new(property.Name, value.TryGetProperty("title", out var title) ? title.GetString()! : property.Name, initial, kind,
            value.TryGetProperty("description", out var description) ? description.GetString() : null,
            value.TryGetProperty("minimum", out var minimum) ? minimum.GetDouble() : null,
            value.TryGetProperty("maximum", out var maximum) ? maximum.GetDouble() : null,
            value.TryGetProperty("enum", out var choices) ? choices.EnumerateArray().Select(Text).ToArray() : null);
    }
    private static string Text(JsonElement value) => value.ValueKind == JsonValueKind.String ? value.GetString()! : value.GetRawText();
}
