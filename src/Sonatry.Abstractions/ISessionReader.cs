namespace Sonatry;

public interface ISessionReader
{
    TranscriptDocument GetTranscript(Guid id);
    ISessionView GetSession(Guid id);
    IReadOnlyList<SessionSnapshot> ListSessions();
}
