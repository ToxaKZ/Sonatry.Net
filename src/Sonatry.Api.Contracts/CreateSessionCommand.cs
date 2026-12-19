
namespace Sonatry.Api;

public sealed record CreateSessionCommand(Guid ImportId, string IdempotencyKey, string? ProfileId = null, string? Title = null, bool KeepAudio = false);
