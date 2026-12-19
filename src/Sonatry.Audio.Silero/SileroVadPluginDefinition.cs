using Sonatry.Configuration;

namespace Sonatry.Audio.Silero;

public static class SileroVadPluginDefinition
{
    public static PluginDefinition Definition { get; } = new("silero-vad", "segmenter", "Выделение речи локальной моделью Silero ONNX.",
    [
        new("modelPath", "Модель Silero", SileroVadOptions.DefaultModelPath, "file",
            Help: "Локальный файл Silero ONNX, совместимый с sherpa-onnx. Относительный путь считается от папки конфигурации. Модель нужно скачать отдельно."),
        new("threshold", "Порог вероятности речи", "0.5", "decimal", Minimum: 0.01, Maximum: 0.99,
            Help: "При меньшем пороге модуль пропускает больше тихой речи, но может чаще принимать шум за речь."),
        new("minimumSpeechMilliseconds", "Минимальная длительность речи, мс", "250", "integer", Minimum: 32, Maximum: 1000,
            Help: "Сколько речи нужно услышать перед открытием сегмента. Модель обрабатывает звук шагами по 32 мс."),
        new("minimumSilenceMilliseconds", "Пауза для завершения сегмента, мс", "500", "integer", Minimum: 50, Maximum: 2000,
            Help: "Завершить сегмент после паузы этой длительности. Непрерывную речь ограничивает длительность сегмента в профиле."),
        new("libraryPath", "sherpa-onnx runtime", "", "string", Help: "Optional path to the sherpa-onnx 2.0.3 C library. Empty selects the bundled RID asset or SONATRY_SHERPA_LIBRARY."),
        new("threads", "Потоки CPU", "1", "integer", Minimum: 1, Maximum: 32,
            Help: "Число потоков CPU для обработки каждой дорожки. Состояние модели у каждой дорожки и сессии своё.")
    ]);
}
