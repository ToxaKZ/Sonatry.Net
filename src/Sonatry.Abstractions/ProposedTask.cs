namespace Sonatry;

public sealed record ProposedTask(string Text, IReadOnlyList<SourceReference> Sources, string? Owner, string? Due);
