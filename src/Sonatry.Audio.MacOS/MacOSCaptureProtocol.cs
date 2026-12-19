using System.Buffers.Binary;
using System.Text;
using System.Text.Json;

namespace Sonatry.Audio.MacOS;

public static class MacOSCaptureProtocol
{
    public const int MaximumLineBytes = 65536;

    public static async Task<string?> ReadLineAsync(Stream stream, CancellationToken cancellationToken)
    {
        using var data = new MemoryStream();
        var single = new byte[1];
        while (await stream.ReadAsync(single, cancellationToken) != 0)
        {
            if (single[0] == '\n') return Encoding.UTF8.GetString(data.GetBuffer(), 0, (int)data.Length);
            if (data.Length >= MaximumLineBytes)
                throw new SonatryException("capture_protocol_error", "Capture helper exceeded its message size limit.");
            data.WriteByte(single[0]);
        }
        if (data.Length != 0) throw new SonatryException("capture_protocol_error", "Capture helper returned an incomplete message.");
        return null;
    }

    public static AudioFrame ReadFrame(JsonElement message, Guid sessionId, TrackInput track, long expectedSequence, long expectedSamples)
    {
        if (message.GetProperty("sequence").GetInt64() != expectedSequence ||
            message.GetProperty("positionSamples").GetInt64() != expectedSamples)
            throw new SonatryException("capture_discontinuity", "Capture helper dropped or reordered audio.");
        var bytes = message.GetProperty("samples").GetBytesFromBase64();
        if (bytes.Length is < 4 or > 16384 || bytes.Length % 4 != 0)
            throw new SonatryException("capture_protocol_error", "Capture helper returned an invalid frame size.");
        var samples = new float[bytes.Length / 4];
        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(i * 4, 4));
            if (!float.IsFinite(samples[i]) || samples[i] is < -1 or > 1)
                throw new SonatryException("capture_protocol_error", "Capture helper returned invalid samples.");
        }
        return new(sessionId, track.Id, expectedSequence, track.Offset + TimeSpan.FromSeconds(expectedSamples / 16000d), samples);
    }
}
