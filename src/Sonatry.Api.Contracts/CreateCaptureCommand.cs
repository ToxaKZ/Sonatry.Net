namespace Sonatry.Api;

public sealed record CreateCaptureCommand(IReadOnlyList<AudioCaptureSelection> Selections, string IdempotencyKey, string? ProfileId = null, string? Title = null);
