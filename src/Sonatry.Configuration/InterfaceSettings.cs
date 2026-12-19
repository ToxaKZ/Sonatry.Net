using System.Collections.ObjectModel;
using System.Text.Json.Serialization;

namespace Sonatry.Configuration;

public sealed record InterfaceSettings
{
    private IReadOnlyDictionary<string, bool> enabled = new ReadOnlyDictionary<string, bool>(new Dictionary<string, bool>());

    [JsonConstructor]
    public InterfaceSettings(bool Tui = true, bool Cli = true, bool Mcp = false, bool Http = false, bool Web = false)
        => enabled = Copy(new Dictionary<string, bool>(StringComparer.Ordinal)
        { ["tui"] = Tui, ["cli"] = Cli, ["mcp"] = Mcp, ["http"] = Http, ["web"] = Web });

    public InterfaceSettings(bool Tui, bool Cli, bool Mcp, bool Http) : this(Tui, Cli, Mcp, Http, false) { }

    // Legacy JSON and source-level accessors; Enabled is the extensible source of truth.
    public bool Tui { get => IsEnabled("tui"); init => Set("tui", value); }
    public bool Cli { get => IsEnabled("cli"); init => Set("cli", value); }
    public bool Mcp { get => IsEnabled("mcp"); init => Set("mcp", value); }
    public bool Http { get => IsEnabled("http"); init => Set("http", value); }
    public bool Web { get => IsEnabled("web"); init => Set("web", value); }
    public IReadOnlyDictionary<string, bool> Enabled { get => enabled; init => enabled = Copy(value); }

    public static InterfaceSettings From(HostConfiguration configuration, bool legacyMcpControl = false)
        => configuration.Interfaces ?? new(Mcp: legacyMcpControl);

    public bool IsEnabled(string id) => enabled.GetValueOrDefault(id);
    public InterfaceSettings SetEnabled(string id, bool value)
    {
        if (!ConfigurationStore.ValidId(id)) throw new ArgumentException("Invalid interface ID: " + id);
        var copy = new Dictionary<string, bool>(enabled, StringComparer.Ordinal) { [id] = value };
        return this with { Enabled = copy };
    }
    public InterfaceSettings Include(IEnumerable<string> ids)
    {
        var result = this;
        foreach (var id in ids) if (!result.Enabled.ContainsKey(id)) result = result.SetEnabled(id, false);
        return result;
    }
    public void Require(string id)
    {
        if (!IsEnabled(id)) throw new SonatryException("interface_disabled", "Interface is disabled: " + id);
    }
    private void Set(string id, bool value) => enabled = Copy(new Dictionary<string, bool>(enabled, StringComparer.Ordinal) { [id] = value });
    private static IReadOnlyDictionary<string, bool> Copy(IReadOnlyDictionary<string, bool> values)
    {
        if (values is null || values.Count > 64 || values.Keys.Any(id => !ConfigurationStore.ValidId(id)))
            throw new SonatryException("invalid_interfaces", "Provide at most 64 valid interface IDs.");
        return new ReadOnlyDictionary<string, bool>(new Dictionary<string, bool>(values, StringComparer.Ordinal));
    }
    public bool Equals(InterfaceSettings? other) => other is not null && enabled.Count == other.enabled.Count &&
        enabled.All(pair => other.enabled.TryGetValue(pair.Key, out var value) && value == pair.Value);
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var pair in enabled.OrderBy(pair => pair.Key, StringComparer.Ordinal)) { hash.Add(pair.Key); hash.Add(pair.Value); }
        return hash.ToHashCode();
    }
}
