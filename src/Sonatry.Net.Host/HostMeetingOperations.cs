using Sonatry.Api;

namespace Sonatry.Net.Host;

internal static class HostMeetingOperations
{
    public static void Register(HostOperationBuilder b, HostOperations o)
    {
        b.Add<SessionOperationInput, MeetingNotesSnapshot>("notes.get", "Заметки встречи и версия", "meeting", ["read"], (i, a) => o.NotesSnapshot(a, i.SessionId));
        b.Add<TextOperationInput, MeetingNotesSnapshot>("notes.set", "Сохранить заметки", "meeting", ["control"], (i, a) => o.SetNotes(a, i.SessionId, i.Text, i.ExpectedRevision), revisionField: "expectedRevision");
        b.Add<TextOperationInput, DerivedArtifact>("draft.update", "Изменить черновик итогов", "meeting", ["control"], (i, a) => o.EditDraft(a, i.SessionId, i.Text, i.ExpectedRevision), revisionField: "expectedRevision");
        b.Add<GoalOperationInput, DerivedArtifact>("goals.update", "Уточнить статус цели встречи", "meeting", ["control"], (i, a) => o.EditGoal(a, i.SessionId, new(i.Goal, i.Status) { ExpectedRevision = i.ExpectedRevision }), revisionField: "expectedRevision");
        b.Add<PageOperationInput, IReadOnlyList<Obligation>>("obligations.list", "Обязательства и задачи", "meeting", ["read"], (i, a) => o.Obligations(a, i.Offset, i.Limit));
        b.Add<ObligationUpdate, OperationAcknowledgement>("obligations.update", "Изменить обязательство", "meeting", ["control"], (i, a) => { o.EditObligation(a, i.Id, i); return new(); }, revisionField: "revision");
        b.Add<TranscriptOperationInput, IReadOnlyList<Obligation>>("tasks.list", "Предложения задач с исходными репликами", "meeting", ["read"], (i, a) => o.TaskProposals(a, i.SessionId, i.Offset, i.Limit));
        b.Add<ProposalOperationInput, Obligation>("tasks.review", "Принять или отклонить предложение задачи", "meeting", ["control"], (i, a) => o.ReviewTaskProposal(a, i.SessionId, i.ProposalId, new(i.Revision, i.Decision)), revisionField: "revision");
        b.Add<EmptyOperationInput, object>("agenda.get", "Повестка по обязательствам", "meeting", ["read"], (_, a) => o.Agenda(a));
    }
}
