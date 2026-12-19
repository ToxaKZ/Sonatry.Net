using System.Buffers;

namespace Sonatry.Net.Host;

internal sealed class ArchiveAudioBatch(AudioFrame first)
{
    private readonly ArrayBufferWriter<float> samples = new(first.Samples.Length);

    public int SampleCount => samples.WrittenCount;

    public bool CanAppend(AudioFrame frame) =>
        first.StartSample is { } start && frame.StartSample is { } next &&
        first.SampleRate == frame.SampleRate && first.Channels == frame.Channels &&
        next >= start && next - start == (ulong)(SampleCount / first.Channels);

    public void Append(AudioFrame frame) => samples.Write(frame.Samples.Span);

    public AudioFrame ToFrame() => first with { Samples = samples.WrittenMemory };
}
