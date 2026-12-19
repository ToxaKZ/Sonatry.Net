using System.Collections.Concurrent;

namespace Sonatry.Net.Host;

internal sealed class ArchiveAudioObserver(Func<IMeetingArchive> archive) : IAudioFrameObserver
{
    // The session pump is the sole writer for its tracks.
    private readonly ConcurrentDictionary<(Guid SessionId, string TrackId), ArchiveAudioBatch> batches = new();

    public void Observe(AudioFrame frame)
    {
        if (frame.OutputName != "archive.audio") return;
        var store = GetStore();
        var key = (frame.SessionId, frame.TrackId);
        // Each append syncs PCM and commits SQLite. Batch one second per track.
        var target = frame.SampleRate * frame.Channels;
        if (batches.TryGetValue(key, out var batch) &&
            (!batch.CanAppend(frame) || batch.SampleCount + frame.Samples.Length > target))
        {
            AppendPending(store, key);
            batch = null;
        }
        if (frame.StartSample is null || frame.Samples.Length >= target)
        {
            store.AppendAudio(frame);
            return;
        }
        batch ??= batches.GetOrAdd(key, _ => new(frame));
        batch.Append(frame);
        if (batch.SampleCount == target) AppendPending(store, key);
    }

    public void Flush(Guid sessionId)
    {
        foreach (var key in batches.Keys.Where(key => key.SessionId == sessionId))
            AppendPending(GetStore(), key);
    }

    private void AppendPending(IAudioFrameStore store, (Guid SessionId, string TrackId) key)
    {
        if (batches.TryRemove(key, out var batch)) store.AppendAudio(batch.ToFrame());
    }

    private IAudioFrameStore GetStore() => archive() as IAudioFrameStore
        ?? throw new SonatryException("audio_retention_unavailable", "The selected archive does not support live audio frames.");
}
