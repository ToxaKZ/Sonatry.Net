using System.Text.Json.Nodes;

namespace Sonatry.Net;

public sealed record CorePlugin(string Type, JsonObject Settings, bool Enabled = true);
