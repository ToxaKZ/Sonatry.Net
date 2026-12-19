namespace Sonatry;

public sealed record ModuleDescriptor(string Id, ModuleKind Kind, int ContractVersion = 1,
    bool IsLocal = true, bool PartialResults = false, bool WordTimestamps = false)
{
    public IReadOnlyList<ProcessingPort>? Consumes { get; init; }
    public IReadOnlyList<ProcessingPort>? Produces { get; init; }
    public string? OwnerId { get; init; }
    public string PipelineId => Kind switch
    {
        ModuleKind.AudioSource => "source:" + Id,
        ModuleKind.SpeechSegmenter => "segmenter:" + Id,
        ModuleKind.SpeechRecognizer => "recognizer:" + Id,
        _ => Id
    };
}
