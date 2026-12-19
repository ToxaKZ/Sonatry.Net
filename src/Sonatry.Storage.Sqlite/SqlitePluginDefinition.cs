using Sonatry.Configuration;

namespace Sonatry.Storage.Sqlite;

public static class SqlitePluginDefinition
{
    public static PluginDefinition Definition { get; } = new("sqlite", "archive", "Store meetings, search indexes, notes and derived artifacts in SQLite.",
    [
        new("databasePath", "Database path", "meetings-vnext.db",
            Help: "Relative paths are resolved beside the host configuration. The database and parent directory are created if missing; one host process owns the archive.")
    ]) { Capabilities = ["archive", "artifact-store", "notes-store"] };
}
