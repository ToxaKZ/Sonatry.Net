using System.Globalization;
using Sonatry.Configuration;

namespace Sonatry.Asr.Parakeet;

public sealed record ParakeetOptions(string EncoderPath, string DecoderPath, string JoinerPath, string TokensPath, int Threads = 2, string? LibraryPath = null)
{
    public void Validate()
    {
        foreach (var parameter in ParakeetPluginDefinition.Definition.Parameters)
            PluginParameterValidator.Validate(parameter, parameter.Key switch
            {
                "encoderPath" => EncoderPath,
                "decoderPath" => DecoderPath,
                "joinerPath" => JoinerPath,
                "tokensPath" => TokensPath,
                "libraryPath" => LibraryPath ?? "",
                "threads" => Threads.ToString(CultureInfo.InvariantCulture),
                _ => throw new InvalidOperationException("Unknown Parakeet parameter.")
            });
    }

    public static ParakeetOptions FromSettings(IReadOnlyDictionary<string, string> settings, Func<string, string> resolvePath)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(resolvePath);
        var parameters = ParakeetPluginDefinition.Definition.Parameters;
        var unknown = settings.Keys.Except(parameters.Select(parameter => parameter.Key)).FirstOrDefault();
        if (unknown is not null) throw new SonatryException("unknown_plugin_setting", "Unknown Parakeet setting: " + unknown);
        var values = parameters.ToDictionary(parameter => parameter.Key, parameter => settings.GetValueOrDefault(parameter.Key, parameter.Default));
        foreach (var parameter in parameters) PluginParameterValidator.Validate(parameter, values[parameter.Key]);
        return new(resolvePath(values["encoderPath"]), resolvePath(values["decoderPath"]), resolvePath(values["joinerPath"]),
            resolvePath(values["tokensPath"]), int.Parse(values["threads"], CultureInfo.InvariantCulture),
            string.IsNullOrWhiteSpace(values["libraryPath"]) ? null : resolvePath(values["libraryPath"]));
    }
}
