namespace Sonatry;

public sealed record AudioCaptureStatus(string SourceId, string DisplayName, bool Available,
    IReadOnlyList<AudioCaptureDevice> Devices, AudioCapturePermission Permission, string? UnavailableReason = null);
