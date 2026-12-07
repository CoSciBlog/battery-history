using BatteryHistory.Contracts;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace BatteryHistory.Desktop;

public sealed partial class MainWindow
{
    private void BuildFpsSettings()
    {
        var option = ViewModel.Preferences.PresentMon;
        var enabled = new CheckBox { Content = T("EnableFps"), IsChecked = option.Enabled };
        var executable = new TextBox { Header = T("PresentMonPath"), Text = option.Path, MaxLength = 500 };
        var target = new TextBox { Header = T("FpsTarget"), Text = option.Target, MaxLength = 128 };
        var work = _pageWork!.Token;
        PageContent.Children.Add(Button(T("Back"), (_, _) => BuildPage("OverlaySettings")));
        PageContent.Children.Add(Text(T("FpsHelp"), secondary: true));
        PageContent.Children.Add(Text(T(PresentMonCapture.SupportsCurrentSystem ? _extras?.FpsError ?? "FpsSystemSupported" : "FpsArchitecture"),
            secondary: true));
        PageContent.Children.Add(Panel(Section(T("FpsSettings"), enabled, executable, target, Button(T("Save"), async (_, _) =>
            await QueryAsync(_ =>
            {
                var wanted = new PresentMonPreferences(enabled.IsChecked == true, executable.Text.Trim(), target.Text.Trim());
                if (!wanted.IsValid() || wanted.Enabled && !File.Exists(wanted.Path))
                    Notice(InfoBarSeverity.Warning, T("FpsBadPath"));
                else
                {
                    var updated = ViewModel.Preferences with { PresentMon = wanted };
                    _preferences.Save(updated);
                    ViewModel.Preferences = updated;
                    Notice(InfoBarSeverity.Success, T("Saved"));
                }
                return Task.CompletedTask;
            }, work)))));
    }

    private void BuildBenchmarks()
    {
        var work = _pageWork!.Token;
        var name = new TextBox { Header = T("BenchmarkName"), MaxLength = 100 };
        var application = new TextBox { Header = T("BenchmarkApplication"), MaxLength = 128 };
        var description = new TextBox { Header = T("BenchmarkDescription"), MaxLength = 1200, AcceptsReturn = true, MinHeight = 75 };
        var graphics = new TextBox { Header = T("BenchmarkGraphics"), MaxLength = 1200, AcceptsReturn = true, MinHeight = 75 };
        var notes = new TextBox { Header = T("Note"), MaxLength = 4000, AcceptsReturn = true, MinHeight = 75 };
        var tags = new TextBox { Header = T("Tags"), MaxLength = 250 };
        var tdp = Numeric("BenchmarkTdp", double.NaN, 1, 500);
        var fpsLimit = Numeric("BenchmarkFpsLimit", double.NaN, 1, 1000);
        var useFps = new CheckBox { Content = T("UseBenchmarkFps"), IsEnabled = ViewModel.Preferences.PresentMon.Enabled };
        var history = new ListView { MaxHeight = 340, SelectionMode = ListViewSelectionMode.Multiple };
        var activePanel = new StackPanel { Spacing = 8 };
        var results = new StackPanel { Spacing = 12 };
        var period = PeriodPicker(10);
        var (custom, from, until) = CustomDates();
        var comparable = new CheckBox { Content = T("ComparableOnly") };
        BenchmarkRun? active = null;
        var runs = Array.Empty<BenchmarkRun>();
        var loaded = DateTimeOffset.MinValue;

        async Task<ActiveBenchmarkReply> Status(CancellationToken token) =>
            await ViewModel.RequestAsync<ActiveBenchmarkReply>(new(CollectorProtocol.Version, CollectorOperation.ActiveBenchmark), token);

        void DrawActive()
        {
            activePanel.Children.Clear();
            if (active is not { } current)
            {
                activePanel.Children.Add(Text(T("NoActiveBenchmark")));
                return;
            }

            var seconds = current.ActiveSeconds;
            if (current.State == BenchmarkState.Running && current.Intervals.LastOrDefault() is { } span)
                seconds += Math.Max(0, (DateTimeOffset.UtcNow - span.Start).TotalSeconds);
            activePanel.Children.Add(Text(ViewModel.Format("BenchmarkStateLine", current.Setup.Name, ViewModel.EnumText(current.State),
                Duration(seconds)), "BodyStrongTextBlockStyle"));
            activePanel.Children.Add(Wrap(
                Button(T(current.State == BenchmarkState.Paused ? "ResumeBenchmark" : "PauseBenchmark"), async (_, _) =>
                    await CommandAsync(new(current.State == BenchmarkState.Paused ? BenchmarkAction.Resume : BenchmarkAction.Pause, current.Id))),
                Button(T("FinishBenchmark"), async (_, _) => await CommandAsync(new(BenchmarkAction.Finish, current.Id)))));
        }

        void DrawHistory()
        {
            history.ItemsSource = runs.Where(run => comparable.IsChecked != true || run.Metrics?.Comparable == true)
                .Select(run => new BenchmarkChoice(run, ViewModel.Format("BenchmarkHistoryLine", run.Setup.Name, Date(run.Started),
                    ViewModel.EnumText(run.State), Duration(run.ActiveSeconds), N(run.Metrics?.DischargedWh, "Wh")))).ToArray();
        }

        async Task LoadAsync(CancellationToken token)
        {
            if (!ReadWindow(period, from, until, out var dates))
                return;
            var state = await Status(token);
            var prior = await ViewModel.RequestAsync<BenchmarkRun[]>(new(CollectorProtocol.Version, CollectorOperation.Benchmarks,
                dates.Start, dates.End, 24), token);
            token.ThrowIfCancellationRequested();
            active = state.Run;
            runs = prior;
            loaded = DateTimeOffset.UtcNow;
            DrawActive();
            DrawHistory();
        }

        Task CommandAsync(BenchmarkCommand command) => QueryAsync(async token =>
        {
            var result = await ViewModel.RequestAsync<BenchmarkRun>(new(CollectorProtocol.Version,
                CollectorOperation.ControlBenchmark, Benchmark: command), token);
            if (result.State == BenchmarkState.Finalizing)
                Notice(InfoBarSeverity.Informational, T("BenchmarkStateFinalizing"));
            await LoadAsync(token);
        }, work);

        period.SelectionChanged += (_, _) => custom.Visibility = period.SelectedIndex == 15 ? Visibility.Visible : Visibility.Collapsed;
        comparable.Click += (_, _) => DrawHistory();
        PageContent.Children.Add(Button(T("FpsSettings"), (_, _) => BuildPage("FpsSettings")));
        PageContent.Children.Add(Panel(Section(T("ActiveBenchmark"), activePanel)));
        PageContent.Children.Add(new Expander
        {
            Header = T("NewBenchmark"),
            Content = Section(T("BenchmarkSetup"), Wrap(name, application, tags, tdp, fpsLimit, useFps),
                description, graphics, notes, Button(T("StartBenchmark"), async (_, _) =>
                {
                    var spec = new BenchmarkSetup(name.Text.Trim(), description.Text, application.Text, tags.Text, notes.Text,
                        Optional(tdp), graphics.Text, double.IsFinite(fpsLimit.Value) ? Integer(fpsLimit) : null,
                        useFps.IsChecked == true ? ViewModel.Preferences.PresentMon.Target : null);
                    if (!spec.IsValid())
                        Notice(InfoBarSeverity.Warning, T("InvalidSettings"));
                    else
                        await CommandAsync(new(BenchmarkAction.Start, Setup: spec));
                }))
        });
        PageContent.Children.Add(Wrap(period, comparable, Button(T("Refresh"), async (_, _) => await QueryAsync(LoadAsync, work))));
        PageContent.Children.Add(custom);
        PageContent.Children.Add(history);
        PageContent.Children.Add(Button(T("ShowBenchmarkComparison"), (_, _) =>
        {
            var selected = history.SelectedItems.OfType<BenchmarkChoice>().Select(item => item.Run).Take(5).ToArray();
            if (selected.Length is < 1 or > 4)
                Notice(InfoBarSeverity.Informational, T("PickBenchmarks"));
            else
                CompareBenchmarks(results, selected);
        }));
        PageContent.Children.Add(results);
        _refreshVisible = async token =>
        {
            if (DateTimeOffset.UtcNow - loaded > TimeSpan.FromSeconds(15))
                await LoadAsync(token);
            else if (active is not null)
                DrawActive();
        };
        DrawActive();
        if (!_smokeTest)
            _ = QueryAsync(LoadAsync, work);
    }

    private void CompareBenchmarks(StackPanel results, BenchmarkRun[] runs)
    {
        results.Children.Clear();
        var batteryIds = runs[0].StartBattery?.BatteryIds.Order(StringComparer.Ordinal).ToArray() ?? [];
        var match = batteryIds.Length > 0 && runs.All(run => run.Metrics?.Comparable == true &&
            run.StartBattery?.BatteryIds.Order(StringComparer.Ordinal).SequenceEqual(batteryIds) == true);
        results.Children.Add(Text(T(match ? "BenchmarkComparable" : "BenchmarkIncomplete"), secondary: true));
        var columns = runs.Select(run =>
        {
            var stats = run.Metrics;
            var block = Section(run.Setup.Name, Text(ViewModel.EnumText(run.State)), Text(string.Join(Environment.NewLine, new[]
            {
                Row(T("BenchmarkApplication"), run.Setup.Application ?? T("Unknown")),
                Row(T("Duration"), Duration(run.ActiveSeconds)), Row(T("StartPercent"), N(run.StartBattery?.Percent, "%")),
                Row(T("EndPercent"), N(run.EndBattery?.Percent, "%")), Row(T("BenchmarkStartWh"), N(run.StartBattery?.RemainingWh, "Wh")),
                Row(T("BenchmarkEndWh"), N(run.EndBattery?.RemainingWh, "Wh")), Row(T("Coverage"), Duration(stats?.CoveredSeconds)),
                Row(T("BenchmarkTdp"), N(run.Setup.ConfiguredTdpW, "W")), Row(T("BenchmarkFpsLimit"), N(run.Setup.FpsLimit, "FPS")),
                Row(T("HistoryMetricDischargedWh"), N(stats?.DischargedWh, "Wh")), Row(T("BenchmarkBatteryAverage"), N(stats?.AverageBatteryW, "W")),
                Row(T("BenchmarkBatteryPeak"), N(stats?.PeakBatteryW, "W")), Row(T("AverageRuntime"), Duration(stats?.FullRuntimeSeconds)),
                Row(ViewModel.EnumText(SurfaceField.Cpu), N(stats?.Cpu?.Mean, "%")), Row(ViewModel.EnumText(SurfaceField.Gpu), N(stats?.Gpu?.Mean, "%")),
                Row(ViewModel.EnumText(SurfaceField.Ram), N(stats?.Ram?.Mean, "MiB")), Row(ViewModel.EnumText(SurfaceField.Vram), N(stats?.Vram?.Mean, "MiB")),
                Row(ViewModel.EnumText(SurfaceField.CpuTemperature), N(stats?.CpuTemperature, "°C")),
                Row(ViewModel.EnumText(SurfaceField.GpuTemperature), N(stats?.GpuTemperature, "°C")),
                Row(ViewModel.EnumText(HardwareMetric.DisplayBrightness), N(stats?.Brightness?.Mean, "%")),
                Row(ViewModel.EnumText(HardwareMetric.DisplayRefresh), N(stats?.Refresh?.Mean, "Hz")),
                Row(ViewModel.EnumText(HardwareMetric.PowerScheme), stats?.PowerProfile ?? T("Unknown")),
                Row(ViewModel.EnumText(HardwareProvider.Wifi), OffOrOn(stats?.Wifi)),
                Row(ViewModel.EnumText(HardwareProvider.Bluetooth), OffOrOn(stats?.Bluetooth)),
                Row(ViewModel.EnumText(HardwareProvider.Wwan), OffOrOn(stats?.Wwan)),
                Row(T("BenchmarkGraphics"), run.Setup.Graphics ?? ""), Row(T("Tags"), run.Setup.Tags ?? ""),
                Row(T("Note"), run.Setup.Notes ?? ""), run.Setup.Description ?? ""
            })));
            foreach (var (title, value, max, unit) in new (string, double?, double, string)[]
            {
                (T("BenchmarkAverageFps"), stats?.Frames?.AverageFps, runs.Max(item => item.Metrics?.Frames?.AverageFps ?? 0), "FPS"),
                (T("BenchmarkOneLow"), stats?.Frames?.OnePercentLowFps, runs.Max(item => item.Metrics?.Frames?.OnePercentLowFps ?? 0), "FPS"),
                (T("BenchmarkFrameP95"), stats?.Frames?.P95Milliseconds, runs.Max(item => item.Metrics?.Frames?.P95Milliseconds ?? 0), "ms"),
                (T("BenchmarkFrameP99"), stats?.Frames?.P99Milliseconds, runs.Max(item => item.Metrics?.Frames?.P99Milliseconds ?? 0), "ms"),
                (T("HistoryMetricDischargedWh"), stats?.DischargedWh, runs.Max(item => item.Metrics?.DischargedWh ?? 0), "Wh"),
                (T("BenchmarkBatteryAverage"), stats?.AverageBatteryW, runs.Max(item => item.Metrics?.AverageBatteryW ?? 0), "W"),
                (T("AverageRuntime"), stats?.FullRuntimeSeconds / 3600d,
                    runs.Max(item => item.Metrics?.FullRuntimeSeconds ?? 0) / 3600d, "h"),
                (ViewModel.EnumText(SurfaceField.CpuTemperature), stats?.CpuTemperature,
                    runs.Max(item => item.Metrics?.CpuTemperature ?? 0), "°C"),
                (ViewModel.EnumText(SurfaceField.GpuTemperature), stats?.GpuTemperature,
                    runs.Max(item => item.Metrics?.GpuTemperature ?? 0), "°C"),
                (ViewModel.EnumText(SurfaceField.FpsPerWatt), stats?.Frames?.BatteryFpsPerWatt,
                    runs.Max(item => item.Metrics?.Frames?.BatteryFpsPerWatt ?? 0), "FPS/W")
            })
            {
                block.Children.Add(Text(Row(title, N(value, unit))));
                if (value is double measured && max > 0)
                    block.Children.Add(new ProgressBar { Value = measured, Maximum = max });
            }
            return (FrameworkElement)Panel(block);
        });
        results.Children.Add(Wrap(columns.ToArray()));
    }

    private sealed record BenchmarkChoice(BenchmarkRun Run, string Caption)
    {
        public override string ToString() => Caption;
    }
}
