namespace Sonatry.Configuration;

public sealed record RecognitionPreviewResult(
    Guid Id,
    DateTimeOffset CreatedAt,
    string ConfigurationRevision,
    string AudioHash,
    RecognitionPreviewOptions Options,
    double ActualDurationSeconds,
    long ElapsedMilliseconds,
    TranscriptDocument Transcript)
{
    public IReadOnlyList<string> ExcludedPostprocessors { get; init; } = [];

    public void ValidateForSave()
    {
        if (Options?.Configuration is null || Transcript?.Session is null)
            throw new SonatryException("invalid_preview", "The preview result is incomplete.");
        if (Transcript.Session.State != SessionState.Completed)
            throw new SonatryException("preview_not_completed", "Run a successful preview before saving its configuration.");
        if (string.IsNullOrWhiteSpace(Options.BaseRevision))
            throw new SonatryException("invalid_preview", "The preview has no base configuration revision. Refresh the configuration and run it again.");
        if (ConfigurationStore.Revision(Options.Configuration) != ConfigurationRevision)
            throw new SonatryException("preview_changed", "The preview configuration was modified. Run it again before saving.");
    }
}
