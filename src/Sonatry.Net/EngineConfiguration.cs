namespace Sonatry.Net;

public sealed record EngineConfiguration(IReadOnlyDictionary<string, CorePlugin> Plugins,
    int MaxConcurrentInference = 1, string? BaseDirectory = null, IReadOnlyList<string>? ModuleLibraries = null);
