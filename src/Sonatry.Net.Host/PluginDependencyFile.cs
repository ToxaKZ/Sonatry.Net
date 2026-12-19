using System.Text.Json;

namespace Sonatry.Net.Host;

internal static class PluginDependencyFile
{
    public static void Validate(string path)
    {
        using var stream = File.OpenRead(path);
        using var json = JsonDocument.Parse(stream);
        var root = json.RootElement;
        try
        {
            // The native resolver assumes the shape of a .NET SDK-generated .deps.json.
            var runtimeTarget = root.GetProperty("runtimeTarget");
            var target = (runtimeTarget.ValueKind == JsonValueKind.String ? runtimeTarget : runtimeTarget.GetProperty("name")).GetString();
            if (string.IsNullOrWhiteSpace(target) || target.Contains('\0')) throw Invalid(path);
            foreach (var library in root.GetProperty("libraries").EnumerateObject())
            {
                if (!library.Name.Contains('/') || !IsString(library.Value, "type") || !IsString(library.Value, "sha512"))
                    throw Invalid(path);
                _ = library.Value.GetProperty("serviceable").GetBoolean();
            }
            foreach (var library in root.GetProperty("targets").GetProperty(target).EnumerateObject())
            {
                foreach (var kind in library.Value.EnumerateObject())
                {
                    if (kind.Name is not ("runtime" or "native" or "resources" or "runtimeTargets")) continue;
                    foreach (var asset in kind.Value.EnumerateObject())
                    {
                        if (asset.Value.ValueKind != JsonValueKind.Object ||
                            kind.Name == "runtimeTargets" && (!IsString(asset.Value, "rid") || !IsString(asset.Value, "assetType")))
                            throw Invalid(path);
                    }
                }
            }
        }
        catch (Exception error) when (error is InvalidOperationException or KeyNotFoundException)
        {
            throw Invalid(path, error);
        }
    }

    private static bool IsString(JsonElement element, string key)
        => element.GetProperty(key).ValueKind == JsonValueKind.String;

    private static IOException Invalid(string path, Exception? inner = null)
        => new($"Файл {Path.GetFileName(path)} должен быть создан сборкой плагина в .NET SDK.", inner);
}
