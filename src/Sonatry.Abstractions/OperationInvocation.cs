using System.Text.Json;

namespace Sonatry;

public sealed record OperationInvocation(JsonElement Input, bool Confirmed = false);
