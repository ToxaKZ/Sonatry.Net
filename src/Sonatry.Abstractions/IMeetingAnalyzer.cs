namespace Sonatry;

public interface IMeetingAnalyzer
{
    string Id { get; }
    TextProviderDescriptor Provider { get; }
    Task<MeetingAnalysisContent> AnalyzeAsync(MeetingAnalysisInput input, CancellationToken cancellationToken);
}
