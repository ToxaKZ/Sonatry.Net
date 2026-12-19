namespace Sonatry.Audio.Segmentation;

public sealed record EnergyVadOptions(float RmsThreshold = 0.01f, int PreRollMilliseconds = 200, int SilenceMilliseconds = 500);
