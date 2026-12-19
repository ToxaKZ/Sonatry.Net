namespace Sonatry.Audio.Silero;

public sealed record SileroVadOptions(string ModelPath, float Threshold = 0.5f,
    int MinimumSpeechMilliseconds = 250, int MinimumSilenceMilliseconds = 500, int Threads = 1)
{
    public const string DefaultModelPath = "models/silero-vad/silero_vad.onnx";

    public void Validate()
    {
        if (!float.IsFinite(Threshold) || Threshold is <= 0 or >= 1 ||
            MinimumSpeechMilliseconds is < 32 or > 1000 || MinimumSilenceMilliseconds is < 50 or > 2000 ||
            Threads is < 1 or > 32)
            throw new SonatryException("invalid_vad_options", "Invalid Silero threshold, speech/silence duration or CPU thread count.");
        if (string.IsNullOrWhiteSpace(ModelPath) || !File.Exists(ModelPath) || new FileInfo(ModelPath).Length == 0)
            throw new SonatryException("vad_model_unavailable", "Choose an existing Silero ONNX model. The module does not download model files.");
    }
}
