namespace Sonatry;

public interface IAudioSource
{
    IAsyncEnumerable<AudioFrame> ReadAsync(Guid sessionId, TrackInput input, CancellationToken cancellationToken);
}
