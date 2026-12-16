using BatteryHistory.Domain;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace BatteryHistory.Desktop;

public sealed partial class DashboardHeader : UserControl
{
    public DashboardHeader()
    {
        InitializeComponent();
        ActualThemeChanged += (_, _) => ApplyAccent();
        ApplyAccent();
    }

    private void ApplyAccent() => Gauge.Foreground = new SolidColorBrush(ActualTheme == ElementTheme.Dark
        ? global::Windows.UI.Color.FromArgb(255, 93, 214, 188) : global::Windows.UI.Color.FromArgb(255, 8, 123, 104));

    private void LayoutChanged(object sender, SizeChangedEventArgs args)
    {
        var wide = args.NewSize.Width >= 610;
        Grid.SetRow(Capacity, wide ? 0 : 1);
        Grid.SetColumn(Capacity, wide ? 1 : 0);
        Layout.ColumnSpacing = wide ? 22 : 0;
        Layout.RowSpacing = wide ? 0 : 12;
    }

    internal void UpdateSummary(ShellViewModel model, Observation? live, EnergySession? session)
    {
        var frame = live?.Snapshot;
        UpdateLevel(model, frame);
        var charging = frame?.Total.Charge == ChargeState.Charging;
        RemainingLabel.Text = model.Text(charging ? "ChargingTime" : "TrayRemainingTime");
        RemainingValue.Text = model.Duration(charging ? frame?.Total.ChargingSeconds
            : frame?.Total.RemainingSeconds ?? frame?.SystemRemainingSeconds);
        FullLabel.Text = model.Text("HistoryMetricPowerW");
        FullValue.Text = model.Number(frame?.Total.PowerW, "W");
        DesignLabel.Text = model.Text("TraySessionStart");
        DesignValue.Text = model.Date(session?.StartedAt);
        SessionDurationLabel.Text = model.Text("SessionDuration");
        SessionDurationValue.Text = model.Duration(session?.ElapsedSeconds, hoursAndMinutesOnly: true);
        SessionDurationLabel.Visibility = SessionDurationValue.Visibility = Visibility.Visible;
        UptimeLabel.Text = model.Text("Uptime");
        UptimeValue.Text = model.Duration(live?.Machine.UptimeMilliseconds / 1000d, hoursAndMinutesOnly: true);
        UptimeLabel.Visibility = UptimeValue.Visibility = Visibility.Visible;
        Context.Text = frame is null ? "" : frame.Presence == BatteryPresence.Absent ? model.Text("NoBattery") : model.EnumText(frame.Power);
    }

    private void UpdateLevel(ShellViewModel model, BatterySnapshot? frame)
    {
        Headline.Text = model.Text("TotalCharge");
        Level.Text = model.Number(frame?.Total.Percent, "%");
        Gauge.Visibility = frame?.Total.Percent is null ? Visibility.Collapsed : Visibility.Visible;
        Gauge.Value = frame?.Total.Percent ?? 0;
        AutomationProperties.SetName(Gauge, Headline.Text);
    }
}
