using System.Globalization;
using BatteryHistory.Contracts;

namespace BatteryHistory.Application;

public sealed class PresentMonCsv(DateTimeOffset utcAnchor, long counterAnchor, long frequency)
{
    private int _time = -1;
    private int _step = -1;
    private int _pid = -1;
    private int _chain = -1;
    private int _name = -1;
    public bool HasHeader => _time >= 0 && _step >= 0 && _pid >= 0 && _chain >= 0 && _name >= 0;

    public (string Stream, PresentFrame Frame)? Parse(string row, string target)
    {
        if (row.Length is 0 or > 4096 || frequency <= 0)
            return null;
        var values = row.Split(',');
        if (values[0].TrimStart('\ufeff').Equals("Application", StringComparison.OrdinalIgnoreCase))
        {
            _name = Find("Application");
            _pid = Find("ProcessID");
            _chain = Find("SwapChainAddress");
            _time = Find("QPCTime");
            _step = Find("MsBetweenPresents");
            return null;
        }
        if (!HasHeader || values.Length <= Math.Max(Math.Max(_time, _step), Math.Max(_chain, Math.Max(_name, _pid))) ||
            !string.Equals(values[_name].Trim('"'), target, StringComparison.OrdinalIgnoreCase) ||
            !int.TryParse(values[_pid], NumberStyles.None, CultureInfo.InvariantCulture, out var process) || process <= 0 ||
            !long.TryParse(values[_time], NumberStyles.None, CultureInfo.InvariantCulture, out var counter) || counter <= 0 ||
            !double.TryParse(values[_step], NumberStyles.Float, CultureInfo.InvariantCulture, out var milliseconds) ||
            milliseconds is not (> 0 and <= 2000) || values[_chain].Length > 30)
            return null;
        var seconds = (counter - counterAnchor) / (double)frequency;
        if (Math.Abs(seconds) > 86400)
            return null;
        return (values[_pid] + ":" + values[_chain], new(utcAnchor.AddSeconds(seconds), milliseconds));

        int Find(string key) => Array.FindIndex(values, value => string.Equals(value.Trim().TrimStart('\ufeff'), key, StringComparison.OrdinalIgnoreCase));
    }
}
