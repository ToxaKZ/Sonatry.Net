using Sonatry.Configuration;

namespace Sonatry.Audio.Segmentation;

public static class EnergyVadPluginDefinition
{
    public static PluginDefinition Definition { get; } = new("energy-vad", "segmenter", "Experimental segmentation by signal energy and silence.",
    [
        new("rmsThreshold", "RMS threshold", "0.01", "decimal",
            Help: "RMS amplitude strictly between 0 and 1. Higher values ignore quieter frames; energy alone does not distinguish speech from other sounds."),
        new("preRollMilliseconds", "Audio before speech (ms)", "200", "integer",
            Help: "Keep this much audio before the first frame above the energy threshold.", Minimum: 0, Maximum: 500),
        new("silenceMilliseconds", "Silence before segment end (ms)", "500", "integer",
            Help: "End the segment after this much consecutive audio below the energy threshold.", Minimum: 100, Maximum: 2000)
    ]);
}
