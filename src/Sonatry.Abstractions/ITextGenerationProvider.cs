namespace Sonatry;

public interface ITextGenerationProvider
{
    TextProviderDescriptor Descriptor { get; }
    Task<string> GenerateJsonAsync(JsonGenerationRequest request, CancellationToken cancellationToken);
}
