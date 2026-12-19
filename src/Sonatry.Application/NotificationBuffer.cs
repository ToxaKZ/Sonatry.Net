namespace Sonatry.Application;

public sealed class NotificationBuffer
{
    private readonly Queue<TranscriptNotice> notices = new();
    public void Add(TranscriptNotice notice) { lock (notices) { notices.Enqueue(notice); if (notices.Count > 32) notices.Dequeue(); } }
    public IReadOnlyList<TranscriptNotice> Snapshot() { lock (notices) return notices.ToArray(); }
}
