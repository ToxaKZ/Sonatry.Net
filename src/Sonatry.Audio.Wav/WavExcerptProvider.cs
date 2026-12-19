namespace Sonatry.Audio.Wav;

public sealed class WavExcerptProvider : IAudioExcerptProvider
{
    public async Task<AudioExcerptInfo> CreateAsync(string inputPath, string outputPath,
        double startSeconds, double durationSeconds, CancellationToken cancellationToken = default)
    {
        var excerpt = await WavExcerpt.CreateAsync(inputPath, outputPath, startSeconds, durationSeconds, cancellationToken);
        return new(excerpt.AudioHash, excerpt.DurationSeconds, excerpt.StartSeconds);
    }
}
