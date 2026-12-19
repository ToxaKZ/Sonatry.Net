
namespace Sonatry.Api;

public sealed record ObligationUpdate(Guid Id, int Revision, string Text, string? Owner, string? Due, string Status);
