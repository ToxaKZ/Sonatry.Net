namespace Sonatry.Configuration;

public sealed record PluginInstance(string Type, bool Enabled, Dictionary<string, string> Settings);
