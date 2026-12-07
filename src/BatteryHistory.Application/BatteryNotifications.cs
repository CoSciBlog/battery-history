using BatteryHistory.Domain;

namespace BatteryHistory.Application;

public enum BatteryNotification
{
    LowCharge, CriticalCharge, LowRuntime, HighDischarge, UnusualEnergy, TargetCharge, FullCharge,
    AdapterConnected, AdapterRemoved, LowHealth, Wear, StandbyDrain, SessionEnded, CollectorOffline
}

public sealed record NotificationRule(BatteryNotification Event, bool Enabled, double Threshold, double Hysteresis, int CooldownMinutes)
{
    public bool IsValid() => Enum.IsDefined(Event) && Threshold is >= 0 and <= 1000 && Hysteresis is >= 0 and <= 100
        && CooldownMinutes is >= 1 and <= 1440;

    public static NotificationRule[] Defaults() => Enum.GetValues<BatteryNotification>().Select(kind =>
    {
        var (threshold, hysteresis) = kind switch
        {
            BatteryNotification.LowCharge => (20, 3), BatteryNotification.CriticalCharge => (7, 3),
            BatteryNotification.LowRuntime => (20, 5), BatteryNotification.HighDischarge => (45, 5),
            BatteryNotification.UnusualEnergy => (30, 5), BatteryNotification.TargetCharge => (80, 3),
            BatteryNotification.FullCharge => (99, 2), BatteryNotification.LowHealth => (70, 5),
            BatteryNotification.Wear => (25, 4), BatteryNotification.StandbyDrain => (1, 0), _ => (0, 0)
        };
        return new NotificationRule(kind, kind is BatteryNotification.LowCharge or BatteryNotification.CriticalCharge,
            threshold, hysteresis, 15);
    }).ToArray();
}

public sealed record BatteryNotice(BatteryNotification Event, double? Value = null);

public sealed class BatteryNotifications
{
    private readonly Dictionary<BatteryNotification, DateTimeOffset> _sent = [];
    private readonly HashSet<BatteryNotification> _active = [];
    private DateTimeOffset? _offlineSince;
    private PowerSource? _power;
    private Guid? _lastEnded;
    private DateTimeOffset _lastSent;
    private bool _canAlertCharge;
    private DateTimeOffset? _highSince;

    public BatteryNotice? Evaluate(DateTimeOffset now, CollectorOverview? latest, bool connected,
        IEnumerable<NotificationRule> configured, EnergySession? ended = null)
    {
        var rules = configured.Where(rule => rule.Enabled).ToDictionary(rule => rule.Event);
        var candidates = new List<BatteryNotice>();
        if (!connected)
        {
            _offlineSince ??= now;
            if (now - _offlineSince >= TimeSpan.FromSeconds(20))
                Crossing(BatteryNotification.CollectorOffline, 1, high: true, threshold: 1);
            return Choose();
        }

        _offlineSince = null;
        _active.Remove(BatteryNotification.CollectorOffline);
        var frame = latest?.Live?.Snapshot;
        if (frame is null)
            return null;

        var total = frame.Total;
        var health = BatteryMath.Health(total.FullWh, total.DesignWh);
        var discharging = frame.Power == PowerSource.Battery;
        var charging = frame.Power == PowerSource.External;
        if (frame.Power != PowerSource.Unknown)
        {
            if (_power is not null && _power != frame.Power)
                Pulse(charging ? BatteryNotification.AdapterConnected : BatteryNotification.AdapterRemoved);
            _power = frame.Power;
        }
        if (total.Charge == ChargeState.Charging)
            _canAlertCharge = true;
        if (discharging)
            _canAlertCharge = false;

        // Evaluate both to clear their latches once the battery recovers.
        Crossing(BatteryNotification.CriticalCharge, discharging ? total.Percent : null, high: false);
        Crossing(BatteryNotification.LowCharge, discharging ? total.Percent : null, high: false);
        if (candidates.Any(item => item.Event == BatteryNotification.CriticalCharge))
            candidates.RemoveAll(item => item.Event == BatteryNotification.LowCharge);
        Crossing(BatteryNotification.LowRuntime,
            discharging ? (total.RemainingSeconds ?? frame.SystemRemainingSeconds) / 60 : null, high: false);
        if (!discharging)
        {
            _active.Remove(BatteryNotification.CriticalCharge);
            _active.Remove(BatteryNotification.LowCharge);
            _active.Remove(BatteryNotification.LowRuntime);
        }

        var watts = discharging ? -total.PowerW : null;
        if (rules.TryGetValue(BatteryNotification.HighDischarge, out var powerRule) && watts >= powerRule.Threshold)
            _highSince ??= now;
        else
            _highSince = null;
        Crossing(BatteryNotification.HighDischarge,
            _highSince.HasValue && now - _highSince >= TimeSpan.FromSeconds(10) ? watts : null, high: true);
        if (watts < powerRule?.Threshold - powerRule?.Hysteresis || !discharging)
            _active.Remove(BatteryNotification.HighDischarge);
        if (latest?.Session is { CoveredSeconds: >= 60, CoveragePercent: >= 60 } session)
            Crossing(BatteryNotification.UnusualEnergy, discharging ? -session.AverageW : null, high: true);
        if (!discharging)
            _active.Remove(BatteryNotification.UnusualEnergy);
        if (charging && _canAlertCharge)
        {
            Crossing(BatteryNotification.FullCharge, total.Percent, high: true);
            Crossing(BatteryNotification.TargetCharge, total.Percent, high: true);
        }
        else
        {
            _active.Remove(BatteryNotification.FullCharge);
            _active.Remove(BatteryNotification.TargetCharge);
        }
        Crossing(BatteryNotification.LowHealth, health, high: false);
        Crossing(BatteryNotification.Wear, health.HasValue ? Math.Max(0, 100 - health.Value) : null, high: true);

        if (ended is { EndedAt: DateTimeOffset end } && end >= now.AddMinutes(-2) && end <= now.AddSeconds(1) && ended.Id != _lastEnded)
        {
            _lastEnded = ended.Id;
            if (ended.StandbySeconds >= 1800 && ended.Quality.HasFlag(DataQuality.Reconstructed) &&
                rules.TryGetValue(BatteryNotification.StandbyDrain, out var rule) &&
                ended.DischargedWh * 3600 / ended.StandbySeconds >= rule.Threshold)
                Pulse(BatteryNotification.StandbyDrain, ended.DischargedWh * 3600 / ended.StandbySeconds);
            Pulse(BatteryNotification.SessionEnded);
        }
        return Choose();

        void Crossing(BatteryNotification kind, double? value, bool high, double? threshold = null)
        {
            if (!rules.TryGetValue(kind, out var rule) || value is not double observed || !double.IsFinite(observed))
                return;
            var limit = threshold ?? rule.Threshold;
            var inside = high ? observed >= limit : observed <= limit;
            var recovered = high ? observed < limit - rule.Hysteresis : observed > limit + rule.Hysteresis;
            if (recovered)
                _active.Remove(kind);
            if (inside && _active.Add(kind))
                Pulse(kind, observed);
        }

        void Pulse(BatteryNotification kind, double? value = null)
        {
            if (rules.TryGetValue(kind, out var rule) &&
                (!_sent.TryGetValue(kind, out var last) || now - last >= TimeSpan.FromMinutes(rule.CooldownMinutes)))
                candidates.Add(new(kind, value));
        }

        BatteryNotice? Choose()
        {
            var next = candidates.OrderBy(item => item.Event == BatteryNotification.CriticalCharge ? -1 : (int)item.Event).FirstOrDefault();
            if (next is null || next.Event != BatteryNotification.CriticalCharge && now - _lastSent < TimeSpan.FromSeconds(20))
                return null;
            _sent[next.Event] = now;
            _lastSent = now;
            return next;
        }
    }
}
