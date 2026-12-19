namespace Sonatry.Configuration;

public sealed class CredentialService(ICredentialStore store)
{
    public ICredentialStore Store { get; } = store;

    public static CredentialService ForConfiguration(string configPath)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(configPath))!;
        return new(new FileCredentialStore(Path.Combine(directory, ".credentials")));
    }

    public IReadOnlyList<string> ListNames() => Store.ListNames();
    public void Set(string name, string secret) => Store.Set(name, secret);
    public bool Remove(string name) => Store.Remove(name);
}
