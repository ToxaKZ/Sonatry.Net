using System.Threading.Channels;

namespace Sonatry.Core;

internal sealed record EventSubscriber(Channel<SessionEvent> Channel, IReadOnlySet<string>? Types)
{
    public bool Accepts(string type) => Types is null || Types.Contains(type);
}
