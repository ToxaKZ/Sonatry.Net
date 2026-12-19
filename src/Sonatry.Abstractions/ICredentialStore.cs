namespace Sonatry;

public interface ICredentialStore
{
    IReadOnlyList<string> ListNames();
    string? Get(string name);
    void Set(string name, string secret);
    bool Remove(string name);
}
