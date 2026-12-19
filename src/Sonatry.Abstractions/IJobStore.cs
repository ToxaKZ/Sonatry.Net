namespace Sonatry;

public interface IJobStore
{
    IReadOnlyDictionary<Guid, JobSnapshot> Read();
    void Write(IReadOnlyDictionary<Guid, JobSnapshot> jobs);
}
