using Sonatry.Configuration;

namespace Sonatry.Asr.Parakeet;

public static class ParakeetPluginDefinition
{
    public const string ModelDirectory = "models/sherpa-onnx-nemo-parakeet-tdt-0.6b-v3-int8/";

    public static PluginDefinition Definition { get; } = new("parakeet", "recognizer", "Локальное распознавание Parakeet TDT v3", [
        new("encoderPath", "Encoder ONNX", ModelDirectory + "encoder.int8.onnx", "file",
            Help: "Encoder из совместимого комплекта sherpa-onnx Parakeet TDT v3. V3 поддерживает русский. Файлы модели скачиваются отдельно; путь считается от папки конфигурации."),
        new("decoderPath", "Decoder ONNX", ModelDirectory + "decoder.int8.onnx", "file",
            Help: "Decoder из того же комплекта и той же версии модели, что encoder."),
        new("joinerPath", "Joiner ONNX", ModelDirectory + "joiner.int8.onnx", "file",
            Help: "Joiner из того же комплекта Parakeet TDT v3."),
        new("tokensPath", "Словарь tokens.txt", ModelDirectory + "tokens.txt", "file",
            Help: "Словарь из того же комплекта. Язык модель выбирает автоматически, поле языка профиля не принуждает декодирование. Если runtime не сообщает язык, результат содержит und."),
        new("libraryPath", "sherpa-onnx runtime", "", "string", Help: "Optional path to the sherpa-onnx 2.0.3 C library. Empty selects the bundled RID asset or SONATRY_SHERPA_LIBRARY."),
        new("threads", "Потоки CPU", "2", "integer", Minimum: 1, Maximum: 32,
            Help: "Число потоков ONNX Runtime. Используется CPU. Состояние каждой реплики изолировано; обращения к одному экземпляру модели выполняются последовательно. Отмена ожидает завершения уже начатого распознавания.")
    ]);
}
