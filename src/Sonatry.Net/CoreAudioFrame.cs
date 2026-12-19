namespace Sonatry.Net;

public sealed record CoreAudioFrame(string Name, string NodeId, string TrackId, ulong StartSample,
    uint SampleRate, uint Channels, int SampleCount);
