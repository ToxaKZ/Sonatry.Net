namespace Sonatry;

// A host plugin can expand its configuration into the graph before the engine owns the session.
public interface ISessionRequestTransform
{
    int Order => 0;
    SessionRequest Transform(SessionRequest request);
}
