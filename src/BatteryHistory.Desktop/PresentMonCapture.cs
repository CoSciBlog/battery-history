using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using BatteryHistory.Application;
using BatteryHistory.Contracts;
using Serilog;

namespace BatteryHistory.Desktop;

public sealed record PresentMonPreferences(bool Enabled = false, string Path = "", string Target = "")
{
    public bool IsValid() => Path is { Length: <= 500 } && Target is { Length: <= 128 } && (!Enabled ||
        System.IO.Path.IsPathFullyQualified(Path) && System.IO.Path.GetFileName(Path).StartsWith("PresentMon", StringComparison.OrdinalIgnoreCase) &&
        System.IO.Path.GetExtension(Path).Equals(".exe", StringComparison.OrdinalIgnoreCase) &&
        ApplicationTelemetryValidation.IsExecutable(Target) && !Target.Contains(','));
}

internal sealed class PresentMonCapture : IDisposable
{
    private const int CaptureSeconds = 120;
    private readonly object _gate = new();
    private readonly Queue<PresentFrame> _recent = new();
    private readonly List<PresentFrame> _pending = [];
    private CancellationTokenSource? _stop;
    private Task? _capture;
    private PresentMonPreferences? _active;
    private bool _disposed;
    private DateTimeOffset _retryAt;
    private string? _error;

    internal string? Error => Volatile.Read(ref _error);
    internal static bool SupportsCurrentSystem => RuntimeInformation.OSArchitecture == Architecture.X64;

    internal void Update(PresentMonPreferences settings, bool wanted)
    {
        if (_disposed)
            return;
        if ((!wanted || settings != _active) && _capture is { IsCompleted: false })
        {
            _stop?.Cancel();
            return;
        }
        if (!wanted || !settings.Enabled)
        {
            Clear();
            return;
        }
        if (_capture is { IsCompleted: false } || DateTimeOffset.UtcNow < _retryAt && settings == _active)
            return;
        _active = settings;
        if (!SupportsCurrentSystem || !settings.IsValid() || !File.Exists(settings.Path))
        {
            Volatile.Write(ref _error, "FpsUnavailable");
            _retryAt = DateTimeOffset.UtcNow.AddSeconds(15);
            return;
        }
        _stop?.Dispose();
        _stop = new CancellationTokenSource();
        var session = "BatteryHistory-" + Guid.NewGuid().ToString("N");
        var token = _stop.Token;
        _capture = Task.Run(() => CaptureAsync(settings, session, token), token);
    }

    internal PresentFrame[] Recent(DateTimeOffset now)
    {
        lock (_gate)
            return _recent.Where(point => point.At >= now.AddSeconds(-20) && point.At <= now.AddSeconds(1)).ToArray();
    }

    internal PresentFrame[] Drain()
    {
        lock (_gate)
        {
            var points = _pending.ToArray();
            _pending.Clear();
            return points;
        }
    }

    private async Task CaptureAsync(PresentMonPreferences preference, string session, CancellationToken stoppingToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        limit.CancelAfter(TimeSpan.FromSeconds(CaptureSeconds + 8));
        using var process = new Process { StartInfo = StartInfo(preference.Path, session,
            "--process_name", preference.Target, "--v1_metrics", "--qpc_time", "--output_stdout", "--no_console_stats",
            "--no_track_input", "--no_track_gpu", "--no_track_display", "--timed",
            CaptureSeconds.ToString(CultureInfo.InvariantCulture), "--terminate_after_timed") };
        var running = false;
        try
        {
            running = process.Start();
            if (!running)
                throw new InvalidOperationException("PresentMon did not start.");
            var drain = DrainErrorsAsync(process.StandardError, limit.Token);
            var utc = DateTimeOffset.UtcNow;
            var parser = new PresentMonCsv(utc, Stopwatch.GetTimestamp(), Stopwatch.Frequency);
            var candidates = new Dictionary<string, List<PresentFrame>>(StringComparer.Ordinal);
            var lockAt = utc.AddSeconds(2);
            string? stream = null;
            while (await process.StandardOutput.ReadLineAsync(limit.Token).ConfigureAwait(false) is { } line)
            {
                if (parser.Parse(line, preference.Target) is not { } parsed || parsed.Frame.At < utc.AddSeconds(-1) ||
                    parsed.Frame.At > DateTimeOffset.UtcNow.AddSeconds(2))
                    continue;
                if (stream is not null)
                {
                    if (stream == parsed.Stream)
                        Add(parsed.Frame);
                    continue;
                }
                if (!candidates.TryGetValue(parsed.Stream, out var frames))
                {
                    if (candidates.Count >= 24)
                        continue;
                    candidates.Add(parsed.Stream, frames = []);
                }
                if (frames.Count < 1200)
                    frames.Add(parsed.Frame);
                if (parsed.Frame.At >= lockAt)
                {
                    var longest = candidates.OrderByDescending(item => item.Value.Count).First();
                    stream = longest.Key;
                    foreach (var frame in longest.Value)
                        Add(frame);
                    candidates.Clear();
                    Volatile.Write(ref _error, null);
                }
            }

            await process.WaitForExitAsync(limit.Token).ConfigureAwait(false);
            await drain.ConfigureAwait(false);
            var failed = process.ExitCode != 0 || !parser.HasHeader;
            Volatile.Write(ref _error, failed ? "FpsUnavailable" : null);
            _retryAt = DateTimeOffset.UtcNow.AddSeconds(failed ? 45 : 0);
        }
        catch (OperationCanceledException) when (limit.IsCancellationRequested)
        {
            if (!stoppingToken.IsCancellationRequested)
            {
                Volatile.Write(ref _error, "FpsUnavailable");
                _retryAt = DateTimeOffset.UtcNow.AddSeconds(45);
            }
        }
        catch (Exception exception) when (exception is IOException or Win32Exception or InvalidOperationException or UnauthorizedAccessException)
        {
            Volatile.Write(ref _error, "FpsUnavailable");
            _retryAt = DateTimeOffset.UtcNow.AddSeconds(45);
            Log.Debug("PresentMon capture unavailable ({Type})", exception.GetType().Name);
        }
        finally
        {
            if (running && !process.HasExited)
            {
                await StopTraceAsync(preference.Path, session).ConfigureAwait(false);
                if (!process.HasExited)
                {
                    try { process.Kill(); }
                    catch (Exception exception) when (exception is InvalidOperationException or Win32Exception) { }
                }
            }
        }
    }

    private static ProcessStartInfo StartInfo(string file, string session, params string[] arguments)
    {
        var info = new ProcessStartInfo(file)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            WorkingDirectory = Path.GetDirectoryName(file)!
        };
        foreach (var arg in new[] { "--session_name", session }.Concat(arguments))
            info.ArgumentList.Add(arg);
        return info;
    }

    private static async Task DrainErrorsAsync(StreamReader stream, CancellationToken token)
    {
        var buffer = new char[1024];
        while (await stream.ReadAsync(buffer, token).ConfigureAwait(false) > 0) { }
    }

    private static async Task StopTraceAsync(string path, string session)
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            using var stop = Process.Start(StartInfo(path, session, "--terminate_existing_session"));
            if (stop is not null)
                await stop.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or Win32Exception or InvalidOperationException or OperationCanceledException) { }
    }

    private void Add(PresentFrame frame)
    {
        lock (_gate)
        {
            _recent.Enqueue(frame);
            while (_recent.Count > 8192 || _recent.TryPeek(out var old) && frame.At - old.At > TimeSpan.FromSeconds(20))
                _recent.Dequeue();
            if (_pending.Count < 4800)
                _pending.Add(frame);
        }
    }

    private void Clear()
    {
        lock (_gate)
        {
            _recent.Clear();
            _pending.Clear();
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _stop?.Cancel();
        try { _capture?.Wait(TimeSpan.FromSeconds(4)); }
        catch (AggregateException exception) when (exception.InnerExceptions.All(error => error is OperationCanceledException)) { }
        _stop?.Dispose();
        Clear();
    }
}
