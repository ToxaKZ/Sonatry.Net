namespace Sonatry.Net.Host;

public sealed record HostIdentity(string Name, IReadOnlyList<string> Permissions)
{
    public static HostIdentity Local { get; } = new("embedded", ["read", "control", "configure"]);
    public void Require(string permission)
    {
        if (!Permissions.Contains(permission, StringComparer.Ordinal))
            throw new SonatryException("forbidden", "This client lacks permission: " + permission);
    }
}
