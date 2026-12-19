namespace Sonatry.Audio.MacOS;

public static class MacOSCaptureHelperPath
{
    public const string Default = "native/Sonatry Capture.app/Contents/MacOS/Sonatry.Capture.MacOS";

    public static string Resolve(string configuredPath, string configurationDirectory, string? applicationDirectory = null)
    {
        var selected = Path.GetFullPath(configuredPath, configurationDirectory);
        if (configuredPath != Default || File.Exists(selected)) return selected;
        applicationDirectory ??= AppContext.BaseDirectory;
        foreach (var candidate in new[]
        {
            Path.Combine(applicationDirectory, "..", "Helpers", "Sonatry Capture.app", "Contents", "MacOS", "Sonatry.Capture.MacOS"),
            Path.Combine(applicationDirectory, "..", "..", "Helpers", "Sonatry Capture.app", "Contents", "MacOS", "Sonatry.Capture.MacOS"),
            Path.Combine(applicationDirectory, Default)
        })
        {
            var path = Path.GetFullPath(candidate);
            if (File.Exists(path)) return path;
        }
        return selected;
    }
}
