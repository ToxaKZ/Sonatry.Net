using System.Text.Json;

namespace Sonatry.Audio.Meter;

public sealed class NativeMeterObserver(string instanceId, AudioMeterStore store) : ISessionObserver
{
    public void Validate(SessionRequest request) { }
    public async Task ObserveAsync(ISessionView session, CancellationToken cancellationToken)
    {
        await using var events = session.Subscribe(256, eventTypes: ["pipeline.output"]);
        await foreach (var item in events.ReadAllAsync(cancellationToken))
        {
            if (item.Type != "pipeline.output" || item.Payload is not JsonElement payload ||
                !payload.TryGetProperty("name", out var name) || name.GetString() != instanceId + ".meter") continue;
            var value = payload.GetProperty("value");
            var reading = new MeterReading(TimeSpan.FromTicks(checked(value.GetProperty("positionUs").GetInt64() * 10)),
                Db(value.GetProperty("rms").GetDouble()), Db(value.GetProperty("peak").GetDouble()),
                value.GetProperty("histogram").EnumerateArray().Select(bin => bin.GetInt64()).ToArray());
            store.Add(session.Id, value.GetProperty("trackId").GetString()!, reading);
        }
    }
    private static double Db(double amplitude) => amplitude > 0 ? Math.Max(-120, 20 * Math.Log10(amplitude)) : -120;
}
