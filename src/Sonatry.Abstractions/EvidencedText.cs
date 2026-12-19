namespace Sonatry;

public sealed record EvidencedText(string Text, IReadOnlyList<SourceReference> Sources);
