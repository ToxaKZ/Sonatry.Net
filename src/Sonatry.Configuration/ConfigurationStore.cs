using System.Text.Json;
using System.Text.RegularExpressions;
using System.Security.Cryptography;

namespace Sonatry.Configuration;

public static class ConfigurationStore
{
    public static JsonSerializerOptions JsonOptions { get; } = new(JsonSerializerDefaults.Web)
    { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    public static HostConfiguration Load(string path)
    {
        if (new FileInfo(path).Length > 1048576) throw new SonatryException("config_too_large", "Configuration exceeds 1 MiB.");
        var config = JsonSerializer.Deserialize<HostConfiguration>(File.ReadAllText(path), JsonOptions)
            ?? throw new SonatryException("invalid_config", "Configuration is empty.");
        Validate(config); return config;
    }
    public static void Save(string path, HostConfiguration config)
        => Write(path, config, expectedRevision: null);

    public static void SaveChecked(string path, HostConfiguration config, string expectedRevision)
    {
        if (string.IsNullOrWhiteSpace(expectedRevision))
            throw new SonatryException("revision_conflict", "The base configuration revision is required.");
        Write(path, config, expectedRevision);
    }

    private static void Write(string path, HostConfiguration config, string? expectedRevision)
    {
        Validate(config);
        path = Path.GetFullPath(path); Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var ownership = LockForWrite(path);
        if (expectedRevision is not null && (!File.Exists(path) || Revision(Load(path)) != expectedRevision))
            throw new SonatryException("revision_conflict", "The working configuration changed. Refresh it before saving this variant.");
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { File.WriteAllText(temporary, JsonSerializer.Serialize(config, JsonOptions)); File.Move(temporary, path, true); }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    private static FileStream LockForWrite(string path)
    {
        try
        {
            var options = new FileStreamOptions { Mode = FileMode.OpenOrCreate, Access = FileAccess.ReadWrite, Share = FileShare.None };
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            return new FileStream(path + ".write.lock", options);
        }
        catch (IOException error)
        {
            throw new SonatryException("configuration_busy", "Another writer is updating the configuration. Try saving again.", error);
        }
    }
    public static HostConfiguration Snapshot(HostConfiguration config)
        => JsonSerializer.Deserialize<HostConfiguration>(JsonSerializer.Serialize(config, JsonOptions), JsonOptions)!;
    public static string Revision(HostConfiguration config)
        => Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(config, JsonOptions)));
    public static void Validate(HostConfiguration config)
    {
        if (config.SchemaVersion != 1 || config.ArtifactStoreId is not null && !ValidId(config.ArtifactStoreId) ||
            config.Plugins is null || config.Profiles is null || config.Plugins.Count > 64 ||
            config.Profiles.Count is < 1 or > 32 || !config.Profiles.ContainsKey(config.ActiveProfile) ||
            string.IsNullOrWhiteSpace(config.ScopeId) || config.ScopeId.Length > 64 ||
            config.Plugins.Any(p => !ValidId(p.Key) || p.Value is null || !ValidId(p.Value.Type) || p.Value.Settings is null ||
                p.Value.Settings.Count > 32 || p.Value.Settings.Any(s => s.Value is null || s.Value.Length > 10000)) ||
            config.Profiles.Any(p => !ValidId(p.Key) || p.Value is null || p.Value.Postprocessors?.Count > 8 ||
                p.Value.Pipeline is { } pipeline && (pipeline.Nodes is null || pipeline.Nodes.Count is < 1 or > 32 ||
                    pipeline.Nodes.Any(node => node is null || !ValidId(node.Id) || string.IsNullOrWhiteSpace(node.ModuleId)) ||
                    pipeline.Outputs?.Count > 128 || pipeline.Outputs?.Any(output => output is null || !ValidId(output.NodeId) ||
                        string.IsNullOrWhiteSpace(output.Port) || string.IsNullOrWhiteSpace(output.Name) || output.Name.Length > 64) == true ||
                    pipeline.Connections?.Count > 128 || pipeline.Connections?.Any(connection => connection is null ||
                        !ValidId(connection.FromNode) || !ValidId(connection.ToNode) ||
                        string.IsNullOrWhiteSpace(connection.FromPort) || string.IsNullOrWhiteSpace(connection.ToPort)) == true)))
            throw new SonatryException("invalid_config", "Invalid configuration version, plugin instances, settings, profiles or scope.");
    }
    public static bool ValidId(string? id) => id is not null && Regex.IsMatch(id, @"^[A-Za-z][A-Za-z0-9._-]{0,63}$");
}
