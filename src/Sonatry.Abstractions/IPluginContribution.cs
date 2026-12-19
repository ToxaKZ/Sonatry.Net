namespace Sonatry;

public interface IPluginContribution
{
    string ContributionId { get; }
    string ContributionKind { get; }
}
