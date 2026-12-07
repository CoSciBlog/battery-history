using System.Diagnostics.Eventing.Reader;
using System.Runtime.InteropServices;
using BatteryHistory.Application;
using BatteryHistory.Domain;

namespace BatteryHistory.Windows;

public sealed class WindowsPowerEvents : IPowerEvents
{
    public IDisposable Subscribe(Action<PowerEvent> receive) => new Subscription(receive);

    private sealed class Subscription : IDisposable
    {
        private readonly Native.Callback _callback;
        private readonly nint _sleep;
        private readonly nint _ac;
        private readonly EventLogWatcher? _events;
        private int _disposed;

        internal Subscription(Action<PowerEvent> receive)
        {
            _callback = (_, type, _) =>
            {
                var signal = type switch
                {
                    4 => PowerEvent.Suspend,
                    18 => PowerEvent.Resume,
                    0x8013 => PowerEvent.AcChanged,
                    _ => PowerEvent.None
                };
                if (signal != PowerEvent.None && Volatile.Read(ref _disposed) == 0)
                    receive(signal);
                return 0;
            };
            var callback = new Native.Parameters { Callback = Marshal.GetFunctionPointerForDelegate(_callback) };
            if (Native.PowerRegisterSuspendResumeNotification(2, in callback, out _sleep) != 0)
                _sleep = 0;
            var powerSource = new Guid("5d3e9a59-e9d5-4b00-a6bd-ff34ff516548");
            if (Native.PowerSettingRegisterNotification(in powerSource, 2, in callback, out _ac) != 0)
                _ac = 0;
            EventLogWatcher? watcher = null;
            try
            {
                const string filters = "*[System[(Provider[@Name='Microsoft-Windows-Kernel-Power'] and " +
                    "(EventID=42 or EventID=506 or EventID=507)) or (Provider[@Name='Microsoft-Windows-Kernel-General'] and EventID=13)]]";
                watcher = new EventLogWatcher(new EventLogQuery("System", PathType.LogName, filters));
                watcher.EventRecordWritten += (_, args) =>
                {
                    using var record = args.EventRecord;
                    var signal = record?.Id switch
                    {
                        42 when WindowsSystemStatus.EventData(record, "EffectiveState") == 5 => PowerEvent.Hibernate,
                        506 => PowerEvent.ModernStandby,
                        507 => PowerEvent.Resume,
                        13 => PowerEvent.Shutdown,
                        _ => PowerEvent.None
                    };
                    if (signal != PowerEvent.None && Volatile.Read(ref _disposed) == 0)
                        receive(signal);
                };
                watcher.Enabled = true;
                _events = watcher;
            }
            catch (Exception exception) when (exception is EventLogException or UnauthorizedAccessException)
            {
                watcher?.Dispose();
            }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
                return;
            _events?.Dispose();
            var sleepError = _sleep == 0 ? 0 : Native.PowerUnregisterSuspendResumeNotification(_sleep);
            var acError = _ac == 0 ? 0 : Native.PowerSettingUnregisterNotification(_ac);
            // If Windows retains a registration, keep the disabled callback valid until process exit.
            if (sleepError != 0 || acError != 0)
                _ = GCHandle.Alloc(_callback);
            GC.KeepAlive(_callback);
        }
    }

    private static class Native
    {
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        internal delegate uint Callback(nint context, uint type, nint setting);

        [StructLayout(LayoutKind.Sequential)]
        internal struct Parameters
        {
            internal nint Callback;
            internal nint Context;
        }

        [DllImport("powrprof.dll", ExactSpelling = true)]
        internal static extern uint PowerRegisterSuspendResumeNotification(uint flags, in Parameters callback, out nint registration);
        [DllImport("powrprof.dll", ExactSpelling = true)]
        internal static extern uint PowerUnregisterSuspendResumeNotification(nint registration);
        [DllImport("powrprof.dll", ExactSpelling = true)]
        internal static extern uint PowerSettingRegisterNotification(in Guid setting, uint flags, in Parameters callback, out nint registration);
        [DllImport("powrprof.dll", ExactSpelling = true)]
        internal static extern uint PowerSettingUnregisterNotification(nint registration);
    }
}
