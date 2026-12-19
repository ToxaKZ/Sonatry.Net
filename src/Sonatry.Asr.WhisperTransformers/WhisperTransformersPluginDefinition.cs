using Sonatry.Configuration;

namespace Sonatry.Asr.WhisperTransformers;

public static class WhisperTransformersPluginDefinition
{
    public static PluginDefinition Definition { get; } = new(
        "whisper-transformers",
        "recognizer",
        "Локальное распознавание Whisper с токенизатором модели",
        [
            new("modelDirectory", "Каталог модели", "models/whisper-transformers", "directory",
                Help: "Choose the directory containing the Safetensors checkpoint, tokenizer and generation_config.json."),
            new("threads", "Потоки CPU", "4", "integer", Minimum: 1, Maximum: 32,
                Help: "Number of CPU threads PyTorch can use for recognition.")
        ]);
}
