namespace Sonatry;

public sealed record SessionQueryDefinition(string Id, string Description, string? CliCommand = null, string? McpTool = null);
