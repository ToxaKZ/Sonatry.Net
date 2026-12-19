namespace Sonatry;

public interface IAudioCaptureProvider
{
    string SourceId { get; }
    Task<AudioCaptureStatus> GetStatusAsync(CancellationToken cancellationToken = default);
    Task<AudioCapturePermission> RequestPermissionAsync(CancellationToken cancellationToken = default);
    TrackInput CreateInput(string trackId, string deviceId);
}
