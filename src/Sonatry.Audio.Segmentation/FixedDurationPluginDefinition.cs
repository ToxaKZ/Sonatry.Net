using Sonatry.Configuration;

namespace Sonatry.Audio.Segmentation;

public static class FixedDurationPluginDefinition
{
    public static PluginDefinition Definition { get; } = new(
        "fixed", "segmenter", "Split audio into bounded segments. The session profile selects the segment duration.", []);
}
