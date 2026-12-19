using System.Text.Json;

namespace Sonatry;

public sealed record JsonGenerationRequest(string SystemPrompt, string UserPrompt, JsonElement Schema, int MaxOutputTokens = 2048);
