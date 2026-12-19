
namespace Sonatry.Api;

public sealed record ConfigurationMutation(string Operation, string? Id = null, string? Key = null, string? Value = null, string? Type = null, bool? Enabled = null);
