using BatteryHistory.Contracts;

namespace BatteryHistory.Desktop;

internal readonly record struct HistoryWindow(DateTimeOffset Start, DateTimeOffset End)
{
    internal static readonly string[] Presets =
    [
        "Minutes5", "Minutes15", "Minutes30", "Hours1", "Hours3", "Hours6", "Hours12", "Hours24",
        "Today", "Yesterday", "Days7", "Days30", "Days90", "Year", "All", "Custom"
    ];

    internal static HistoryWindow Resolve(int index, DateTimeOffset now, HistoryCatalog? catalog,
        DateTimeOffset? start = null, DateTimeOffset? end = null)
    {
        var local = now.LocalDateTime;
        var today = new DateTimeOffset(local.Date);
        var lower = index switch
        {
            0 => now.AddMinutes(-5),
            1 => now.AddMinutes(-15),
            2 => now.AddMinutes(-30),
            3 => now.AddHours(-1),
            4 => now.AddHours(-3),
            5 => now.AddHours(-6),
            6 => now.AddHours(-12),
            7 => now.AddHours(-24),
            8 => today,
            9 => new DateTimeOffset(local.Date.AddDays(-1)),
            10 => now.AddDays(-7),
            11 => now.AddDays(-30),
            12 => now.AddDays(-90),
            13 => now.AddYears(-1),
            14 => catalog?.FirstSample ?? DateTimeOffset.UnixEpoch,
            15 => start ?? now.AddDays(-1),
            _ => now.AddDays(-1)
        };
        var upper = index == 9 ? today : index == 15 ? end ?? now : now.AddSeconds(1);
        return lower < upper ? new(lower, upper) : new(upper.AddSeconds(-1), upper);
    }
}
