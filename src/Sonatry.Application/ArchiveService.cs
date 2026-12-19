using Sonatry.Core;

namespace Sonatry.Application;

public sealed class ArchiveService(IMeetingArchive archive, CoreHost host, SessionService? sessions, IArtifactStore? artifacts = null)
{
    public ArchiveService(IMeetingArchive archive, CoreHost host) : this(archive, host, null) { }

    public IReadOnlyList<SessionSnapshot> List(int offset = 0, int limit = 50) => archive.List(offset, limit);
    public IReadOnlyList<SearchHit> Search(string query, int offset = 0, int limit = 50) => archive.Search(query, offset, limit);
    public TranscriptDocument Get(Guid id) => archive.Get(id);
    public string GetNotes(Guid id) { _ = archive.Get(id); return archive.GetNotes(id); }
    public void SetNotes(Guid id, string notes) { _ = archive.Get(id); archive.SetNotes(id, notes); }
    public MeetingNotesSnapshot GetNotesSnapshot(Guid id) { _ = archive.Get(id); return archive.GetNotesSnapshot(id); }
    public MeetingNotesSnapshot UpdateNotes(Guid id, string notes, int expectedRevision)
    { _ = archive.Get(id); return archive.UpdateNotes(id, notes, expectedRevision); }
    public IReadOnlyList<RetainedAudio> GetAudio(Guid id) { _ = archive.Get(id); return archive.GetAudio(id); }
    public async Task DeleteAsync(Guid id)
    {
        var live = host.ListSessions().FirstOrDefault(s => s.Id == id);
        if (live is not null && !CallSession.IsTerminal(live.State))
            throw new SonatryException("invalid_state", "Stop the active session before deleting it.");
        if (live is not null && sessions is not null) await sessions.ReleaseForDeletionAsync(id);
        else await host.RemoveSessionAsync(id);
        if (artifacts is not null && !ReferenceEquals(archive, artifacts)) artifacts.DeleteSessionArtifacts(id);
        archive.Delete(id);
    }
}
