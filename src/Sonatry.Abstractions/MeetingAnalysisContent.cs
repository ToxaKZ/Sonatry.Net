namespace Sonatry;

public sealed record MeetingAnalysisContent(string Summary, IReadOnlyList<EvidencedText> Decisions,
    IReadOnlyList<ProposedTask> Tasks, IReadOnlyList<EvidencedText> OpenQuestions, string FollowUp,
    IReadOnlyList<GoalFinding> Goals, IReadOnlyList<EvidencedText> Conflicts, bool FollowUpUserEdited = false);
