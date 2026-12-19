using System.Buffers.Binary;
using System.Runtime.CompilerServices;

namespace Sonatry.Audio.Wav;

// Streaming RIFF/WAVE PCM16, 16 kHz, mono/stereo. Stereo is downmixed, never labeled as two speakers.
public sealed class WavAudioSource : IAudioSource
{
    public async IAsyncEnumerable<AudioFrame> ReadAsync(Guid sessionId, TrackInput input,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(input.Location, FileMode.Open, FileAccess.Read, FileShare.Read,
            65536, FileOptions.Asynchronous | FileOptions.SequentialScan);
        var header = new byte[12];
        if (stream.Length < 12) throw Invalid("WAV header is missing.");
        await stream.ReadExactlyAsync(header, cancellationToken);
        if (!header.AsSpan(0, 4).SequenceEqual("RIFF"u8) || !header.AsSpan(8, 4).SequenceEqual("WAVE"u8))
            throw Invalid("Expected a RIFF/WAVE file.");
        var riffEnd = 8L + BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(4));
        if (riffEnd > stream.Length || riffEnd < 12) throw Invalid("Truncated RIFF container.");
        var chunkHeader = new byte[8];
        ushort channels = 0;
        ushort blockAlign = 0;
        long dataStart = 0, dataSize = 0;
        while (stream.Position + 8 <= riffEnd)
        {
            await stream.ReadExactlyAsync(chunkHeader, cancellationToken);
            var size = BinaryPrimitives.ReadUInt32LittleEndian(chunkHeader.AsSpan(4));
            var next = stream.Position + size + (size & 1);
            if (next > riffEnd) throw Invalid("Truncated WAV chunk.");
            if (chunkHeader.AsSpan(0, 4).SequenceEqual("fmt "u8))
            {
                if (size < 16) throw Invalid("Invalid WAV format chunk.");
                var format = new byte[16];
                await stream.ReadExactlyAsync(format, cancellationToken);
                var encoding = BinaryPrimitives.ReadUInt16LittleEndian(format);
                channels = BinaryPrimitives.ReadUInt16LittleEndian(format.AsSpan(2));
                var sampleRate = BinaryPrimitives.ReadUInt32LittleEndian(format.AsSpan(4));
                var byteRate = BinaryPrimitives.ReadUInt32LittleEndian(format.AsSpan(8));
                blockAlign = BinaryPrimitives.ReadUInt16LittleEndian(format.AsSpan(12));
                var bits = BinaryPrimitives.ReadUInt16LittleEndian(format.AsSpan(14));
                if (encoding != 1 || channels is < 1 or > 2 || sampleRate != 16000 || bits != 16 ||
                    blockAlign != channels * 2 || byteRate != 16000 * blockAlign)
                    throw new SonatryException("unsupported_audio", "Use PCM16 little-endian WAV, 16 kHz, mono or stereo. Convert with ffmpeg first.");
            }
            else if (chunkHeader.AsSpan(0, 4).SequenceEqual("data"u8))
            {
                dataStart = stream.Position;
                dataSize = size;
                if (channels != 0) break;
            }
            stream.Position = next;
        }
        if (channels == 0 || dataStart == 0 || dataSize == 0 || dataSize % blockAlign != 0)
            throw Invalid("WAV must contain a valid format and nonempty, complete PCM frames.");
        stream.Position = dataStart;
        var bytes = new byte[16000 * blockAlign];
        long samplesRead = 0, sequence = 0;
        while (dataSize > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var count = (int)Math.Min(bytes.Length, dataSize);
            await stream.ReadExactlyAsync(bytes.AsMemory(0, count), cancellationToken);
            var samples = new float[count / blockAlign];
            for (var i = 0; i < samples.Length; i++)
            {
                var left = BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(i * blockAlign));
                var right = channels == 2 ? BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(i * blockAlign + 2)) : left;
                samples[i] = (left + right) / 65536f;
            }
            yield return new(sessionId, input.Id, sequence++, input.Offset + TimeSpan.FromSeconds(samplesRead / 16000d), samples);
            samplesRead += samples.Length;
            dataSize -= count;
        }
    }
    private static SonatryException Invalid(string message) => new("invalid_audio", message);
}
