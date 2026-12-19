namespace Sonatry.Audio.MacOS;

public sealed record MacOSCaptureDefinition(string SourceId, string Kind, string HelperPath, int QueueCapacity = 32);
