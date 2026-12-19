using System.Globalization;
using Sonatry.Configuration;

namespace Sonatry.Asr.Whisper;

public sealed record WhisperOptions(string ModelPath, int Threads = WhisperOptions.DefaultThreads, bool UseGpu = false)
{
    public const string DefaultModelPath = "models/ggml-base.bin";
    public const int DefaultThreads = 4;
    public const int MinimumThreads = 1;
    public const int MaximumThreads = 32;

    public void Validate()
    {
        foreach (var parameter in WhisperPluginDefinition.Definition.Parameters)
            PluginParameterValidator.Validate(parameter, parameter.Key switch
            {
                "modelPath" => ModelPath,
                "threads" => Threads.ToString(CultureInfo.InvariantCulture),
                "useGpu" => UseGpu ? "true" : "false",
                _ => throw new InvalidOperationException("Unknown Whisper parameter.")
            });
    }

    public static WhisperOptions FromSettings(IReadOnlyDictionary<string, string> settings, Func<string, string> resolvePath)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(resolvePath);
        var parameters = WhisperPluginDefinition.Definition.Parameters;
        var unknown = settings.Keys.Except(parameters.Select(p => p.Key)).FirstOrDefault();
        if (unknown is not null) throw new SonatryException("unknown_plugin_setting", "Unknown Whisper setting: " + unknown);
        var values = parameters.ToDictionary(p => p.Key, p => settings.GetValueOrDefault(p.Key, p.Default));
        foreach (var parameter in parameters) PluginParameterValidator.Validate(parameter, values[parameter.Key]);
        return new(resolvePath(values["modelPath"]), int.Parse(values["threads"], CultureInfo.InvariantCulture), bool.Parse(values["useGpu"]));
    }
}
