using System.Globalization;

namespace Sonatry.Configuration;

public static class PluginParameterValidator
{
    public static void Validate(PluginParameter parameter, string? value)
    {
        ArgumentNullException.ThrowIfNull(parameter);
        if (value is null || value.Length > 10000)
            throw Invalid(parameter, "Provide a value of at most 10000 characters.");
        double? number = null;
        switch (parameter.Kind)
        {
            case "boolean":
                if (!bool.TryParse(value, out _)) throw Invalid(parameter, "Use true or false.");
                break;
            case "integer":
                if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var integer))
                    throw Invalid(parameter, "Provide a whole number.");
                number = integer;
                break;
            case "decimal":
                if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var real) || !double.IsFinite(real))
                    throw Invalid(parameter, "Provide a finite number using a decimal point.");
                number = real;
                break;
            case "json":
                try { using var document = System.Text.Json.JsonDocument.Parse(value); }
                catch (System.Text.Json.JsonException) { throw Invalid(parameter, "Provide valid JSON."); }
                break;
            case "file":
            case "directory":
                if (string.IsNullOrWhiteSpace(value) || value.IndexOf('\0') >= 0)
                    throw Invalid(parameter, $"Provide a {parameter.Kind} path. Relative paths are resolved against the configuration directory.");
                break;
        }
        if (number is not null && (parameter.Minimum is not null && number < parameter.Minimum || parameter.Maximum is not null && number > parameter.Maximum))
            throw Invalid(parameter, "Allowed range: " + (parameter.Minimum?.ToString(CultureInfo.InvariantCulture) ?? "unbounded") +
                " to " + (parameter.Maximum?.ToString(CultureInfo.InvariantCulture) ?? "unbounded") + ".");
        if (parameter.Choices is not null && !parameter.Choices.Contains(value, StringComparer.Ordinal))
            throw Invalid(parameter, "Choose one of: " + string.Join(", ", parameter.Choices) + ".");
    }

    private static SonatryException Invalid(PluginParameter parameter, string message)
        => new("invalid_plugin_setting", "Setting '" + parameter.Key + "': " + message);
}
