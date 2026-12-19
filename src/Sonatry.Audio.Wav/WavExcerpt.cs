using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Sonatry.Audio.Wav;

public static class WavExcerpt
{
    public static async Task<WavExcerptInfo> CreateAsync(string inputPath, string outputPath,
        double startSeconds, double durationSeconds, CancellationToken token = default)
    {
        if (!double.IsFinite(startSeconds) || startSeconds < 0 || startSeconds >= long.MaxValue / 16000d ||
            !double.IsFinite(durationSeconds) || durationSeconds <= 0 || durationSeconds > 120)
            throw new SonatryException("invalid_preview_range", "Choose a finite nonnegative start and duration greater than zero, up to 120 seconds.");
        var firstSample = checked((long)Math.Round(startSeconds * 16000));
        var requestedSamples = checked((long)Math.Round(durationSeconds * 16000));
        if (requestedSamples < 1) throw new SonatryException("invalid_preview_range", "The excerpt must include at least one sample.");
        var source = new WavAudioSource();
        long position = 0;
        long written = 0;
        await using (var output = new FileStream(outputPath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 65536, FileOptions.Asynchronous))
        {
            await output.WriteAsync(new byte[44], token);
            await foreach (var frame in source.ReadAsync(Guid.NewGuid(), new("excerpt", "wav", inputPath), token))
            {
                var skip = (int)Math.Clamp(firstSample - position, 0, frame.Samples.Length);
                var take = (int)Math.Min(frame.Samples.Length - skip, requestedSamples - written);
                if (take > 0)
                {
                    var bytes = new byte[take * sizeof(short)];
                    for (var index = 0; index < take; index++)
                    {
                        var sample = Math.Clamp((int)Math.Round(frame.Samples.Span[skip + index] * 32768), short.MinValue, short.MaxValue);
                        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(index * sizeof(short)), (short)sample);
                    }
                    await output.WriteAsync(bytes, token);
                    written += take;
                }
                position += frame.Samples.Length;
                if (written == requestedSamples) break;
            }
            if (written == 0) throw new SonatryException("preview_audio_empty", "The selected interval lies outside the WAV audio.");
            output.Position = 0;
            using var header = new BinaryWriter(output, System.Text.Encoding.ASCII, leaveOpen: true);
            header.Write("RIFF"u8); header.Write(checked(36 + (int)written * 2));
            header.Write("WAVEfmt "u8); header.Write(16); header.Write((short)1); header.Write((short)1);
            header.Write(16000); header.Write(32000); header.Write((short)2); header.Write((short)16);
            header.Write("data"u8); header.Write(checked((int)written * 2));
            header.Flush();
        }
        await using var excerpt = File.OpenRead(outputPath);
        var hash = await SHA256.HashDataAsync(excerpt, token);
        return new(Convert.ToHexStringLower(hash), written / 16000d, firstSample / 16000d);
    }
}
