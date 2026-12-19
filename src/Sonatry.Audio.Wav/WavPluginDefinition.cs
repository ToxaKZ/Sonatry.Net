using Sonatry.Configuration;

namespace Sonatry.Audio.Wav;

public static class WavPluginDefinition
{
    public static PluginDefinition Definition { get; } = new(
        "wav", "audio-source", "Read 16 kHz PCM16 WAV files, with stereo downmix.", [])
    { Capabilities = ["audio-source", "audio-excerpt"] };
}
