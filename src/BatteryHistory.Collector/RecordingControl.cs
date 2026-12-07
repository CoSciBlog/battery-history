using System.Text.Json;
using BatteryHistory.Application;
using BatteryHistory.Contracts;
using BatteryHistory.Domain;

namespace BatteryHistory.Collector;

internal sealed class RecordingControl
{
    private readonly string _file;
    private readonly RecordingOptions _options;
    private readonly CollectorRuntime _runtime;
    private RecordingPreference _value;

    public RecordingControl(StoragePaths paths, RecordingOptions options, CollectorRuntime runtime)
    {
        _file = Path.Combine(paths.Config, "recording-preference.json");
        _options = options;
        _runtime = runtime;
        _value = new(false, options.SampleSeconds);
        try
        {
            if (File.Exists(_file) && JsonSerializer.Deserialize<RecordingPreference>(File.ReadAllText(_file)) is { } saved
                && Valid(saved))
                _value = saved;
        }
        catch (JsonException)
        {
            // Recover from a manually edited or incomplete preference file.
        }
    }

    public RecordingPreference Value => Volatile.Read(ref _value);

    public bool Valid(RecordingPreference value) => value.SampleSeconds is >= 1 and <= 300
        && value.SampleSeconds <= _options.MaximumGapSeconds && value.SampleSeconds <= _options.HealthSeconds;

    public void Set(RecordingPreference value)
    {
        if (value == Value)
            return;
        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
        var temporary = _file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(value));
            File.Move(temporary, _file, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
        Volatile.Write(ref _value, value);
        _runtime.Signals.Writer.TryWrite(PowerEvent.None);
    }
}
