namespace Sonatry;

public interface ISegmentPostprocessor
{
    string Id { get; }
    string ConfigurationFingerprint { get; }
    TextProviderDescriptor Provider { get; }
    Task<SegmentProcessingResult> ProcessAsync(SegmentProcessingInput input, CancellationToken cancellationToken);
}
