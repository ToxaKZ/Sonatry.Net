using Sonatry.Core;

namespace Sonatry.Application;

public static class TranscriptRules
{
    // Call before Start, then observe this task. A slow output faults its subscription, never the ASR session.
    public static async Task ObserveAsync(ISessionView session, IReadOnlyList<ITranscriptRule> rules,
        Func<TranscriptNotice, Task> output, CancellationToken cancellationToken = default)
    {
        await using var events = session.Subscribe(128, eventTypes: ["transcript.segment"]);
        await foreach (var item in events.ReadAllAsync(cancellationToken))
            if (item.Payload is TranscriptSegment segment)
                foreach (var rule in rules)
                    foreach (var notice in rule.Evaluate(segment)) await output(notice);
    }
}
