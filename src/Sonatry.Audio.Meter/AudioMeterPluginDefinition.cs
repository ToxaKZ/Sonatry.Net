using Sonatry.Configuration;

namespace Sonatry.Audio.Meter;

public static class AudioMeterPluginDefinition
{
    public static PluginDefinition Definition { get; } = new("audio-meter", "audio-source", "Measure RMS and peak levels, with signal charts and amplitude histograms.",
    [
        new("sourceId", "Audio source instance", "wav", "plugin:audio-source",
            Help: "Wrap an enabled audio source instance to measure its signal while preserving its audio and capture controls.")
    ]) { Capabilities = ["audio-source", "panel"] };
}
