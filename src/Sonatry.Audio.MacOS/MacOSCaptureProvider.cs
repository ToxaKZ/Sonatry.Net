using System.Diagnostics;
using System.Text.Json;

namespace Sonatry.Audio.MacOS;

public sealed class MacOSCaptureProvider(MacOSCaptureDefinition definition) : IAudioCaptureProvider
{
    public string SourceId => definition.SourceId;

    public async Task<AudioCaptureStatus> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        var displayName = definition.Kind == "microphone" ? "Микрофон" : "Системный звук";
        if (!OperatingSystem.IsMacOSVersionAtLeast(14, 2))
            return Unavailable("Native capture requires macOS 14.2 or later.");
        if (!File.Exists(definition.HelperPath))
            return Unavailable("Native capture helper is not built: " + definition.HelperPath);
        try
        {
            using var document = await CommandAsync("devices", definition.Kind, cancellationToken);
            var devices = document.RootElement.GetProperty("devices").EnumerateArray().Select(d => new AudioCaptureDevice(
                d.GetProperty("id").GetString()!, d.GetProperty("name").GetString()!, d.GetProperty("isDefault").GetBoolean())).ToArray();
            return new(SourceId, displayName, true, devices, ReadPermission(document.RootElement.GetProperty("permission")));
        }
        catch (SonatryException error) { return Unavailable(error.Message); }

        AudioCaptureStatus Unavailable(string reason) => new(SourceId, displayName, false, [], new("unavailable", false, reason), reason);
    }

    public async Task<AudioCapturePermission> RequestPermissionAsync(CancellationToken cancellationToken = default)
    {
        using var document = await CommandAsync("permission", definition.Kind, cancellationToken);
        return ReadPermission(document.RootElement.GetProperty("permission"));
    }

    public TrackInput CreateInput(string trackId, string deviceId)
    {
        if (string.IsNullOrWhiteSpace(deviceId) || deviceId.Length > 1024 || deviceId.Any(char.IsControl))
            throw new SonatryException("invalid_capture_device", "Invalid capture device identifier.");
        return new(trackId, SourceId, deviceId);
    }

    private async Task<JsonDocument> CommandAsync(string command, string kind, CancellationToken cancellationToken)
    {
        if (!OperatingSystem.IsMacOSVersionAtLeast(14, 2))
            throw new SonatryException("capture_unavailable", "Native capture requires macOS 14.2 or later.");
        using var process = new Process { StartInfo = new(definition.HelperPath) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false } };
        process.StartInfo.ArgumentList.Add(command);
        process.StartInfo.ArgumentList.Add(kind);
        try { process.Start(); }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException)
        { throw new SonatryException("capture_helper_unavailable", "Cannot launch native capture helper: " + error.Message); }
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(command == "permission" ? 5 : 1));
        try
        {
            // The helper has a bounded single-line response; drain stderr without exposing its contents.
            var stderr = process.StandardError.ReadToEndAsync(timeout.Token);
            using var output = new BufferedStream(process.StandardOutput.BaseStream, 16384);
            var line = await MacOSCaptureProtocol.ReadLineAsync(output, timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            await stderr;
            if (process.ExitCode != 0 || line is null)
                throw new SonatryException("capture_helper_failed", "Native capture discovery/permission request failed.");
            return JsonDocument.Parse(line);
        }
        finally
        {
            if (!process.HasExited) { process.Kill(entireProcessTree: true); await process.WaitForExitAsync(CancellationToken.None); }
        }
    }

    private static AudioCapturePermission ReadPermission(JsonElement permission) => new(
        permission.GetProperty("state").GetString()!, permission.GetProperty("canRequest").GetBoolean(), permission.GetProperty("message").GetString()!);
}
