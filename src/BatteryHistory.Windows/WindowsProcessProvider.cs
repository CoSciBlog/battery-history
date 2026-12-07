using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Principal;
using BatteryHistory.Contracts;
using Microsoft.Win32.SafeHandles;

namespace BatteryHistory.Windows;

public sealed partial class WindowsProcessProvider : IDisposable
{
    private const string GpuDedicated = @"\GPU Process Memory(*)\Dedicated Usage";
    private readonly Dictionary<(int Pid, long Start), Counter> _previous = [];
    private readonly HashSet<(int Pid, long Start)> _sent = [];
    private readonly int _processorCount = Math.Max(1, Environment.ProcessorCount);
    private PdhCounters? _gpu;
    private long _last = Stopwatch.GetTimestamp();

    public ProcessObservation[] Read(DateTimeOffset utc, int session, double maximumSeconds, bool gpuLoad, bool gpuMemory,
        IReadOnlyDictionary<int, double> foreground, CancellationToken token)
    {
        if (session < 1)
            return [];
        using var identity = WindowsIdentity.GetCurrent();
        var owner = identity.User;
        if (owner is null)
            return [];
        var stamp = Stopwatch.GetTimestamp();
        var elapsed = Stopwatch.GetElapsedTime(_last, stamp).TotalSeconds;
        _last = stamp;
        elapsed = elapsed <= maximumSeconds ? elapsed : 0;
        var gpu = ReadGpu(gpuLoad, gpuMemory);
        var present = new Dictionary<(int Pid, long Start), Counter>();
        var candidates = new List<ProcessObservation>();
        var processes = Process.GetProcesses();
        var allWindowsPids = processes.Select(process => process.Id).ToHashSet();
        var sampledAt = utc.ToFileTime();
        try
        {
            foreach (var process in processes)
            {
                token.ThrowIfCancellationRequested();
                if (present.Count >= 2048)
                    break;
                try
                {
                    if (process.Id <= 0 || process.SessionId != session ||
                        ReadOne(process.Id, owner, _previous) is not Counter current || current.Started > sampledAt)
                        continue;
                    var key = (process.Id, current.Started);
                    present.Add(key, current);
                    _previous.TryGetValue(key, out var before);
                    var age = Math.Max(0, (utc - DateTimeOffset.FromFileTime(current.Started)).TotalSeconds);
                    var observed = before is not null ? Math.Min(elapsed, age) : 0;
                    var supplied = foreground.GetValueOrDefault(process.Id);
                    var foregroundSeconds = double.IsFinite(supplied) ? Math.Clamp(supplied, 0, observed) : 0;
                    double? cpu = observed > 0 && before is not null && current.CpuTicks >= before.CpuTicks ?
                        Math.Clamp((current.CpuTicks - before.CpuTicks) / 10_000_000d / observed / _processorCount * 100, 0, 100) : null;
                    candidates.Add(new(process.Id, DateTimeOffset.FromFileTime(current.Started).ToUniversalTime(), current.File,
                        observed, foregroundSeconds, cpu, gpu.Load.GetValueOrDefault(process.Id), current.MemoryMiB,
                        gpu.Memory.GetValueOrDefault(process.Id), Difference(current.Read, before?.Read, observed),
                        Difference(current.Write, before?.Write, observed)));
                }
                catch (Exception exception) when (exception is InvalidOperationException or Win32Exception or UnauthorizedAccessException
                    or ArgumentOutOfRangeException) { }
            }
        }
        finally
        {
            foreach (var process in processes)
                process.Dispose();
        }

        foreach (var key in _sent)
        {
            if (present.ContainsKey(key) || !_previous.TryGetValue(key, out var former) ||
                allWindowsPids.Contains(key.Pid) && !present.Keys.Any(active => active.Pid == key.Pid))
                continue;
            candidates.Add(new(key.Pid, DateTimeOffset.FromFileTime(key.Start).ToUniversalTime(), former.File,
                0, 0, null, null, null, null, null, null, utc));
        }
        _sent.RemoveWhere(key => !present.ContainsKey(key));
        _previous.Clear();
        foreach (var (key, counter) in present)
            _previous.Add(key, counter);
        var chosen = candidates.OrderByDescending(item => item.EndedAt.HasValue)
            .ThenByDescending(item => item.ForegroundSeconds).ThenByDescending(item => item.CpuPercent)
            .ThenByDescending(item => item.MemoryMiB).Take(256).ToArray();
        foreach (var item in chosen)
        {
            if (item.EndedAt is null)
                _sent.Add((item.Pid, item.StartedAt.ToFileTime()));
        }
        return chosen;
    }

    private static double? Difference(ulong? current, ulong? previous, double observed) =>
        observed > 0 && current.HasValue && previous.HasValue && current >= previous
            ? (current.Value - previous.Value) / 1024d : null;

    private (Dictionary<int, double?> Load, Dictionary<int, double?> Memory) ReadGpu(bool load, bool memory)
    {
        if (!load && !memory)
        {
            _gpu?.Dispose();
            _gpu = null;
            return ([], []);
        }
        if (_gpu is null)
        {
            _gpu = new();
            _gpu.Add(WindowsHardwareCounters.GpuUsage);
            _gpu.Add(GpuDedicated);
        }
        _gpu.Collect();
        var loads = load ? _gpu.Read(WindowsHardwareCounters.GpuUsage).Select(row =>
            WindowsHardwareCounters.TryParseEngine(row.Instance, out var engine) ? (Engine: engine, Value: row.Value) : default)
            .Where(item => item.Engine is not null).GroupBy(item => item.Engine!.Pid).ToDictionary(group => group.Key,
                group => (double?)Math.Clamp(group.GroupBy(item => (item.Engine!.Adapter, item.Engine.Index))
                    .Max(items => items.Sum(item => item.Value)), 0, 100)) : [];
        var capacities = memory ? _gpu.Read(GpuDedicated).Select(row => (Pid: MemoryPid(row.Instance), row.Value))
            .Where(row => row.Pid > 0 && row.Value >= 0).GroupBy(row => row.Pid).ToDictionary(group => group.Key,
                group => (double?)group.Sum(row => row.Value) / (1024d * 1024)) : [];
        return (loads, capacities);
    }

    private static int MemoryPid(string instance)
    {
        var match = instance.AsSpan();
        if (!match.StartsWith("pid_", StringComparison.OrdinalIgnoreCase))
            return -1;
        var rest = match[4..];
        var end = rest.IndexOf('_');
        return end > 0 && int.TryParse(rest[..end], NumberStyles.None, CultureInfo.InvariantCulture, out var pid) ? pid : -1;
    }

    private static unsafe Counter? ReadOne(int pid, SecurityIdentifier owner, Dictionary<(int, long), Counter> cache)
    {
        using var handle = OpenProcess(0x1000, false, (uint)pid);
        if (handle.IsInvalid || !GetProcessTimes(handle, out var start, out _, out var kernel, out var user))
            return null;
        var ticks = start.Ticks;
        if (ticks <= 0)
            return null;
        string? executable;
        if (cache.TryGetValue((pid, ticks), out var known))
            executable = known.File;
        else
        {
            if (!OwnedBy(handle, owner))
                return null;
            uint length = 32768;
            var path = new char[length];
            fixed (char* buffer = path)
                executable = QueryFullProcessImageName(handle, 0, buffer, ref length) && length <= path.Length
                    ? Path.GetFileName(new string(path, 0, checked((int)length))) : null;
            if (!ApplicationTelemetryValidation.IsExecutable(executable))
                return null;
        }
        var memory = new MemoryCounters { Size = (uint)Marshal.SizeOf<MemoryCounters>() };
        var ram = GetProcessMemoryInfo(handle, ref memory, memory.Size) ? (double?)memory.WorkingSet / (1024 * 1024) : null;
        var hasIo = GetProcessIoCounters(handle, out var io);
        return new(ticks, executable!, kernel.Ticks + user.Ticks, ram, hasIo ? io.ReadBytes : null, hasIo ? io.WriteBytes : null);
    }

    private static bool OwnedBy(SafeProcessHandle process, SecurityIdentifier owner)
    {
        if (!OpenProcessToken(process, 8, out var token))
        {
            token?.Dispose();
            return false;
        }
        using (token)
        using (var identity = new WindowsIdentity(token.DangerousGetHandle()))
            return identity.User is { } current && owner.Equals(current);
    }

    public void Dispose()
    {
        _gpu?.Dispose();
        _previous.Clear();
        _sent.Clear();
    }

    private sealed record Counter(long Started, string File, long CpuTicks, double? MemoryMiB, ulong? Read, ulong? Write);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeFileTime
    {
        public uint Low, High;
        public readonly long Ticks => ((long)High << 32) | Low;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct IoCounters { public ulong ReadOperations, WriteOperations, OtherOperations, ReadBytes, WriteBytes, OtherBytes; }
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryCounters
    {
        public uint Size, Faults;
        public nuint PeakWorkingSet, WorkingSet, QuotaPeakPaged, QuotaPaged, QuotaPeakNonPaged, QuotaNonPaged,
            Pagefile, PeakPagefile, PrivateUsage;
    }

    [LibraryImport("kernel32")]
    private static partial SafeProcessHandle OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint process);
    [LibraryImport("kernel32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetProcessTimes(SafeProcessHandle handle, out NativeFileTime creation, out NativeFileTime end,
        out NativeFileTime kernel, out NativeFileTime user);
    [LibraryImport("advapi32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool OpenProcessToken(SafeProcessHandle process, uint access, out SafeAccessTokenHandle token);
    [LibraryImport("kernel32", EntryPoint = "QueryFullProcessImageNameW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool QueryFullProcessImageName(SafeProcessHandle process, uint flags, char* buffer, ref uint length);
    [LibraryImport("kernel32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetProcessIoCounters(SafeProcessHandle process, out IoCounters counters);
    [LibraryImport("kernel32", EntryPoint = "K32GetProcessMemoryInfo")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetProcessMemoryInfo(SafeProcessHandle process, ref MemoryCounters counters, uint bytes);
}
