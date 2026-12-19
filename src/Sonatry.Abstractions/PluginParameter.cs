namespace Sonatry.Configuration;

public sealed record PluginParameter(string Key, string Description, string Default = "", string Kind = "string",
    string? Help = null, double? Minimum = null, double? Maximum = null, IReadOnlyList<string>? Choices = null);
