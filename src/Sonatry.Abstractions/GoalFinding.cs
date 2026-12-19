namespace Sonatry;

public sealed record GoalFinding(string Goal, string Status, IReadOnlyList<SourceReference> Sources, bool UserEdited = false);
