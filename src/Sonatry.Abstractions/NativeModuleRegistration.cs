using System.Text.Json.Nodes;

namespace Sonatry;

public sealed record NativeModuleRegistration(string Id, string Type, JsonObject Settings);
