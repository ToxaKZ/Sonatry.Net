namespace Sonatry.Configuration;

public sealed record RecognitionPreviewOptions(
    HostConfiguration Configuration,
    string ProfileId,
    double StartSeconds = 0,
    double DurationSeconds = 15,
    string? BaseRevision = null)
{
    public const double MaximumDurationSeconds = 120;

    public void ValidateRange()
    {
        if (Configuration is null || string.IsNullOrWhiteSpace(ProfileId))
            throw new SonatryException("invalid_preview", "Choose a draft configuration and profile.");
        if (!double.IsFinite(StartSeconds) || StartSeconds < 0 || StartSeconds >= long.MaxValue / 16000d ||
            !double.IsFinite(DurationSeconds) || DurationSeconds <= 0 || DurationSeconds > MaximumDurationSeconds)
            throw new SonatryException("invalid_preview_range", "Choose a finite nonnegative start and duration greater than zero, up to 120 seconds.");
    }
}
