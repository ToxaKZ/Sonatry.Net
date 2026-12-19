namespace Sonatry;

public interface ISessionObserver
{
    void Validate(SessionRequest request);
    Task ObserveAsync(ISessionView session, CancellationToken cancellationToken);
    void ForgetSession(Guid sessionId) { }
}
