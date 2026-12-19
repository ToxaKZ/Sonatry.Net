using System.Globalization;
using Sonatry.Configuration;

namespace Sonatry.Asr.Whisper;

public static class WhisperPluginDefinition
{
    public static PluginDefinition Definition { get; } = new("whisper", "recognizer", "Локальное распознавание речи Whisper", [
        new("modelPath", "Модель", WhisperOptions.DefaultModelPath, "file",
            Help: "Локальный файл модели Whisper в формате GGML (.bin). Относительный путь считается от папки конфигурации. Модель должна уже быть скачана; выбор файла не запускает загрузку."),
        new("threads", "Потоки CPU", WhisperOptions.DefaultThreads.ToString(CultureInfo.InvariantCulture), "integer",
            Help: "Число потоков декодера для каждой дорожки. Большее значение увеличивает нагрузку на CPU и не всегда ускоряет распознавание. По умолчанию 4.",
            Minimum: WhisperOptions.MinimumThreads, Maximum: WhisperOptions.MaximumThreads),
        new("useGpu", "Ускорение GPU", "false", "boolean",
            Help: "Запрашивает ускорение на совместимом GPU. На macOS используется Metal из native runtime Whisper. Если GPU или соответствующий runtime недоступен, native runtime может остаться на CPU. По умолчанию выключено.")
    ]);
}
