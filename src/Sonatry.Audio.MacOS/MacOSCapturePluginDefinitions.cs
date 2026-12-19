using Sonatry.Configuration;

namespace Sonatry.Audio.MacOS;

public static class MacOSCapturePluginDefinitions
{
    private static IReadOnlyList<PluginParameter> Parameters { get; } =
    [
        new("helperPath", "Native capture executable", MacOSCaptureHelperPath.Default, "file",
            Help: "Select the executable inside Sonatry Capture.app. Relative paths are resolved beside the host configuration; the standard default also checks the application bundle."),
        new("queueCapacity", "Buffered audio frames per track", "32", "integer",
            Help: "Each frame holds 100 ms of audio. A full queue stops capture with an overrun error instead of silently dropping audio.", Minimum: 2, Maximum: 256)
    ];

    public static PluginDefinition Microphone { get; } = new(
        "macos-microphone", "audio-source", "Capture a selected microphone through CoreAudio on macOS 14.2 or later.", Parameters)
    { Capabilities = ["audio-source", "audio-capture"] };

    public static PluginDefinition System { get; } = new(
        "macos-system", "audio-source", "Capture a selected macOS output with a CoreAudio process tap on macOS 14.2 or later.", Parameters)
    { Capabilities = ["audio-source", "audio-capture"] };
}
