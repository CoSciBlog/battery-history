using BatteryHistory.Domain;

namespace BatteryHistory.Application;

public sealed class DemoBatteryProvider(TimeProvider clock) : IBatteryProvider
{
    private int _sample;

    public ValueTask<BatterySnapshot> ReadAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var step = Interlocked.Increment(ref _sample) - 1;
        var remaining = 36 - step % 100 * 0.02;
        var batteries = new BatteryReading[]
        {
            new("demo-1", BatterySource.Demo, DataQuality.Demo, "Demo", "A", "Li-Ion", false,
                100 * remaining / 48, remaining, 48, 52, -12, 12, 61, 31, ChargeState.Discharging),
            new("demo-2", BatterySource.Demo, DataQuality.Demo, "Demo", "B", "Li-Ion", false,
                50, 12, 24, 25, -5, 10, 4, null, ChargeState.Discharging)
        };
        var total = BatteryMath.Aggregate(batteries, null, false);
        return ValueTask.FromResult(new BatterySnapshot(clock.GetUtcNow(), PowerSource.Battery, BatteryPresence.Present,
            BatterySource.Demo, batteries, total with { Quality = total.Quality | DataQuality.Demo }, 0));
    }
}
