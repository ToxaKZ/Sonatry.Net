using Sonatry.Configuration;

namespace Sonatry.Asr.NemoStreaming;

public static class NemoStreamingPluginDefinition
{
    private const string ModelDirectory = "models/nemo-streaming/";

    public static PluginDefinition Definition { get; } = new("nemo-streaming", "recognizer", "Потоковое распознавание NeMo", [
        new("encoderPath", "Encoder ONNX", ModelDirectory + "encoder.int8.onnx", "file",
            Help: "Select the encoder from a streaming NeMo transducer export compatible with sherpa-onnx."),
        new("decoderPath", "Decoder ONNX", ModelDirectory + "decoder.int8.onnx", "file",
            Help: "Select the separate decoder file from the same export as the encoder."),
        new("joinerPath", "Joiner ONNX", ModelDirectory + "joiner.int8.onnx", "file",
            Help: "This recognizer requires the joiner in a separate ONNX file."),
        new("tokensPath", "Словарь tokens.txt", ModelDirectory + "tokens.txt", "file",
            Help: "Use the token vocabulary included with the NeMo model."),
        new("libraryPath", "sherpa-onnx runtime", "", "string", Help: "Empty selects the bundled sherpa-onnx 2.0.3 library or SONATRY_SHERPA_LIBRARY."),
        new("threads", "Потоки CPU", "2", "integer", Minimum: 1, Maximum: 32,
            Help: "Number of CPU threads ONNX Runtime can use for recognition."),
        new("featureDimension", "Число мел-каналов", "128", "integer", Help: "Use the value required by the export.", Choices: ["80", "128"])
    ]);
}
