using System.Security.Cryptography;
using System.Text.Json;
using Sonatry.Api;

namespace Sonatry.Net.Host;

public sealed class HostCommandLedger
{
    public const int MaximumCommands = 2048;
    public static TimeSpan CompletedRetention => TimeSpan.FromDays(7);
    private readonly object sync = new();
    private readonly string path;
    private readonly TimeProvider time;
    private Dictionary<string, IdempotentCommand> commands;
    public HostCommandLedger(string configurationPath) : this(configurationPath, TimeProvider.System) { }
    public HostCommandLedger(string configurationPath, TimeProvider time)
    {
        this.time = time;
        path = Path.Combine(Path.GetDirectoryName(configurationPath)!, "server-commands.json");
        commands = HostStateFile.Read<Dictionary<string, IdempotentCommand>>(path) ?? new();
        foreach (var (key, command) in commands.ToArray())
            if (command.CreatedAt is null) commands[key] = command with { CreatedAt = time.GetUtcNow() };
    }
    public Guid Execute(string operation, string key, object payload, Func<Guid> create, Action? validate = null)
        => ExecuteAsync(operation, key, payload, () => Task.FromResult(create()), validate).GetAwaiter().GetResult();

    public async Task<Guid> ExecuteAsync(string operation, string key, object payload, Func<Task<Guid>> create, Action? validate = null)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > 128 || key.Any(character => character > 127 || char.IsControl(character)))
            throw new ArgumentException("IdempotencyKey must contain 1–128 ASCII characters.");
        var compound = operation + ":" + key;
        var hash = Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(payload, ApiJson.Options)));
        lock (sync)
        {
            var existing = Existing(commands, compound, hash);
            if (existing.HasValue) return existing.Value;
        }
        validate?.Invoke();
        lock (sync)
        {
            var updated = new Dictionary<string, IdempotentCommand>(commands);
            var cutoff = time.GetUtcNow() - CompletedRetention;
            foreach (var item in updated.Where(item => Resolved(item.Value) && item.Value.CreatedAt < cutoff).ToArray())
                updated.Remove(item.Key);
            var existing = Existing(updated, compound, hash);
            if (existing.HasValue) return existing.Value;
            while (updated.Count >= MaximumCommands)
            {
                var oldest = updated.Where(item => Resolved(item.Value))
                    .OrderBy(item => item.Value.CreatedAt).ThenBy(item => item.Key, StringComparer.Ordinal).FirstOrDefault();
                if (oldest.Key is null)
                    throw new SonatryException("command_ledger_full", "The command window contains only unresolved outcomes; inspect them before retrying.");
                updated.Remove(oldest.Key);
            }
            updated.Add(compound, new(hash, "reserved") { CreatedAt = time.GetUtcNow() });
            HostStateFile.Write(path, updated);
            commands = updated;
        }
        var id = await create();
        lock (sync)
        {
            var updated = new Dictionary<string, IdempotentCommand>(commands)
            { [compound] = commands[compound] with { Status = "completed", ResourceId = id } };
            HostStateFile.Write(path, updated);
            commands = updated;
        }
        return id;
    }

    private static bool Resolved(IdempotentCommand command) => command.Status == "completed" && command.ResourceId.HasValue;

    private Guid? Existing(IReadOnlyDictionary<string, IdempotentCommand> entries, string key, string hash)
    {
        if (!entries.TryGetValue(key, out var previous)) return null;
        if (Resolved(previous) && previous.CreatedAt < time.GetUtcNow() - CompletedRetention) return null;
        if (previous.Hash != hash) throw new SonatryException("idempotency_conflict", "This key was used with different input.");
        if (previous.ResourceId.HasValue) return previous.ResourceId.Value;
        throw new SonatryException("command_outcome_unknown", "This command did not record a final resource. Inspect host state before submitting a new key.");
    }
}
