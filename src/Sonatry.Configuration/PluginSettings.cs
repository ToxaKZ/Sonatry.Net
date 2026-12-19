using System.Globalization;

namespace Sonatry.Configuration;

public static class PluginSettings
{
    public static string GetString(this PluginInstance instance, string key, string fallback = "")
        => instance.Settings.GetValueOrDefault(key, fallback);

    public static int GetInt32(this PluginInstance instance, string key, int fallback)
        => int.Parse(instance.GetString(key, fallback.ToString(CultureInfo.InvariantCulture)), CultureInfo.InvariantCulture);

    public static float GetSingle(this PluginInstance instance, string key, float fallback)
        => float.Parse(instance.GetString(key, fallback.ToString(CultureInfo.InvariantCulture)), CultureInfo.InvariantCulture);

    public static bool GetBoolean(this PluginInstance instance, string key, bool fallback = false)
        => bool.Parse(instance.GetString(key, fallback.ToString()));
}
