namespace Sonatry;

public sealed record RecognitionSegment(TimeSpan Start, TimeSpan End, string Text, string Language,
    string? SpeakerId = null);
