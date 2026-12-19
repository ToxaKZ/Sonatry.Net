using Sonatry.Configuration;

namespace Sonatry.Asr.Qwen3;

public static class Qwen3PluginDefinition
{
    private const string ModelDirectory = "models/qwen3-asr/";

    public static PluginDefinition Definition { get; } = new("qwen3-asr", "recognizer", "Локальное распознавание Qwen3-ASR", [
        new("frontendPath", "Conv frontend ONNX", ModelDirectory + "conv_frontend.onnx", "file",
            Help: "Select the convolutional frontend from the same sherpa-onnx export as the encoder and decoder."),
        new("encoderPath", "Encoder ONNX", ModelDirectory + "encoder.int8.onnx", "file",
            Help: "Select the Qwen3-ASR encoder that matches the frontend."),
        new("decoderPath", "Decoder ONNX", ModelDirectory + "decoder.int8.onnx", "file",
            Help: "Select the Qwen3-ASR decoder that matches the encoder and tokenizer."),
        new("tokenizerDirectory", "Каталог токенизатора", ModelDirectory + "tokenizer", "directory",
            Help: "Choose the export directory that contains vocab.json, merges.txt and tokenizer_config.json."),
        new("libraryPath", "sherpa-onnx runtime", "", "string", Help: "Empty selects the bundled sherpa-onnx 2.0.3 library or SONATRY_SHERPA_LIBRARY."),
        new("threads", "Потоки CPU", "2", "integer", Minimum: 1, Maximum: 32,
            Help: "Number of CPU threads ONNX Runtime can use for recognition."),
        new("maxNewTokens", "Максимум токенов на фрагмент", "256", "integer", Minimum: 1, Maximum: 512,
            Help: "The decoder stops at this many tokens per speech segment. A low limit can cut off longer sentences.")
    ]);
}
