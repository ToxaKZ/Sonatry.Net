namespace Sonatry;

public sealed record TextProviderDescriptor(string Id, string Model, bool IsLocal, int MaxInputCharacters = 6000,
    string? ConfigurationFingerprint = null);
