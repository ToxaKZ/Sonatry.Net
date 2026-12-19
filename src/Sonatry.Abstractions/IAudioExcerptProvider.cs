namespace Sonatry;

public interface IAudioExcerptProvider
{
    Task<AudioExcerptInfo> CreateAsync(string inputPath, string outputPath,
        double startSeconds, double durationSeconds, CancellationToken cancellationToken = default);
}
