namespace Sonatry;

public interface IAudioFrameObserver
{
    void Observe(AudioFrame frame);

    /// <summary>Commits pending audio after this session stops producing frames.</summary>
    void Flush(Guid sessionId) { }
}
