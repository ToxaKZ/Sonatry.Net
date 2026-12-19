using Sonatry.Core;

namespace Sonatry.Application;

public sealed class AudioCaptureService(IEnumerable<IAudioCaptureProvider> providers, SessionService sessions)
{
    private readonly IReadOnlyDictionary<string, IAudioCaptureProvider> providers = providers.ToDictionary(p => p.SourceId, StringComparer.Ordinal);

    public async Task<IReadOnlyList<AudioCaptureStatus>> ListAsync(CancellationToken cancellationToken = default)
        => await Task.WhenAll(providers.Values.Select(p => p.GetStatusAsync(cancellationToken)));

    public Task<AudioCapturePermission> RequestPermissionAsync(string sourceId, CancellationToken cancellationToken = default)
        => Require(sourceId).RequestPermissionAsync(cancellationToken);

    public async Task<CallSession> StartAsync(string title, IReadOnlyList<AudioCaptureSelection> selections,
        SessionProfile profile, CancellationToken cancellationToken = default)
    {
        ValidateSelections(selections);
        var tracks = new List<TrackInput>();
        foreach (var selection in selections)
        {
            var provider = Require(selection.SourceId);
            var status = await provider.GetStatusAsync(cancellationToken);
            if (!status.Available) throw new SonatryException("capture_unavailable", status.UnavailableReason ?? "Capture source is unavailable.");
            if (status.Permission.State is "denied" or "restricted")
                throw new SonatryException("capture_permission_denied", status.Permission.Message);
            if (!status.Devices.Any(d => d.Id == selection.DeviceId))
                throw new SonatryException("capture_device_unavailable", "Selected capture device is no longer available.");
            tracks.Add(provider.CreateInput(selection.TrackId, selection.DeviceId));
        }
        cancellationToken.ThrowIfCancellationRequested();
        return sessions.Start(new(title, tracks, profile));
    }

    public void ValidateSelections(IReadOnlyList<AudioCaptureSelection> selections)
    {
        if (selections is null || selections.Count is < 1 or > 8 || selections.Any(s => s is null ||
                string.IsNullOrWhiteSpace(s.SourceId) || s.SourceId.Length > 64 || string.IsNullOrWhiteSpace(s.TrackId) || s.TrackId.Length > 64 ||
                string.IsNullOrWhiteSpace(s.DeviceId) || s.DeviceId.Length > 1024 || s.DeviceId.Any(char.IsControl)) ||
            selections.Select(s => s.TrackId).Distinct(StringComparer.Ordinal).Count() != selections.Count ||
            selections.Select(s => s.SourceId).Distinct(StringComparer.Ordinal).Count() != selections.Count)
            throw new SonatryException("invalid_capture_selection", "Select distinct capture sources and track IDs.");
        foreach (var selection in selections) _ = Require(selection.SourceId);
    }

    private IAudioCaptureProvider Require(string sourceId) => !string.IsNullOrWhiteSpace(sourceId) && providers.TryGetValue(sourceId, out var provider)
        ? provider : throw new SonatryException("capture_source_unavailable", "Capture source is not registered: " + sourceId);
}
