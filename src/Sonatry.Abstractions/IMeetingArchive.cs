namespace Sonatry;

public interface IMeetingArchive
{
    void SaveSession(SessionSnapshot snapshot);
    void SaveSegment(TranscriptSegment segment);
    TranscriptDocument Get(Guid id);
    IReadOnlyList<SessionSnapshot> List(int offset = 0, int limit = 50);
    IReadOnlyList<SearchHit> Search(string query, int offset = 0, int limit = 50);
    string GetNotes(Guid id);
    MeetingNotesSnapshot GetNotesSnapshot(Guid id);
    void SetNotes(Guid id, string notes);
    MeetingNotesSnapshot UpdateNotes(Guid id, string notes, int expectedRevision);
    void RetainAudio(Guid id, string trackId, string sourcePath);
    IReadOnlyList<RetainedAudio> GetAudio(Guid id);
    void Delete(Guid id);
}
