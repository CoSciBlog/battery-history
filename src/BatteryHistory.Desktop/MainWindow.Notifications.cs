using BatteryHistory.Application;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace BatteryHistory.Desktop;

public sealed partial class MainWindow
{
    internal bool DeliverNotice(BatteryNotice notice)
    {
        var title = ViewModel.EnumText(notice.Event);
        var unit = notice.Event switch
        {
            BatteryNotification.LowRuntime => "min",
            BatteryNotification.HighDischarge or BatteryNotification.UnusualEnergy => "W",
            BatteryNotification.StandbyDrain => "Wh/h", _ => "%"
        };
        var message = notice.Value.HasValue && notice.Event != BatteryNotification.CollectorOffline
            ? ViewModel.Format("NoticeMeasured", N(notice.Value, unit)) : T("AppTitle");
        return _tray?.Notify(title, message, notice.Event is BatteryNotification.CriticalCharge or BatteryNotification.CollectorOffline) == true;
    }

    private void BuildNotificationSettings()
    {
        var work = _pageWork!.Token;
        var controls = ViewModel.Preferences.Notifications.OrderBy(item => item.Event).Select(rule =>
        {
            var thresholds = rule.Event is not (BatteryNotification.AdapterConnected or BatteryNotification.AdapterRemoved
                or BatteryNotification.CollectorOffline or BatteryNotification.SessionEnded);
            return (Rule: rule, Enabled: new CheckBox { Content = ViewModel.EnumText(rule.Event), IsChecked = rule.Enabled },
                Threshold: Numeric("NoticeThreshold", rule.Threshold, 0, 1000),
                Hysteresis: Numeric("NoticeHysteresis", rule.Hysteresis, 0, 100),
                Cooldown: Numeric("NoticeCooldown", rule.CooldownMinutes, 1, 1440),
                Thresholds: thresholds);
        }).ToArray();
        PageContent.Children.Add(Text(T("NoticeHelp"), secondary: true));
        foreach (var item in controls)
        {
            item.Threshold.IsEnabled = item.Hysteresis.IsEnabled = item.Thresholds;
            PageContent.Children.Add(Panel(Section(ViewModel.EnumText(item.Rule.Event),
                Wrap(item.Enabled, item.Threshold, item.Hysteresis, item.Cooldown))));
        }
        PageContent.Children.Add(Button(T("Save"), async (_, _) => await QueryAsync(_ =>
        {
            var updated = ViewModel.Preferences with
            {
                Notifications = controls.Select(item => item.Rule with
                {
                    Enabled = item.Enabled.IsChecked == true, Threshold = item.Threshold.Value,
                    Hysteresis = item.Hysteresis.Value, CooldownMinutes = Integer(item.Cooldown)
                }).ToArray()
            };
            if (!updated.IsValid())
                Notice(InfoBarSeverity.Warning, T("InvalidSettings"));
            else
            {
                _preferences.Save(updated);
                ViewModel.Preferences = updated;
                Notice(InfoBarSeverity.Success, T("Saved"));
            }
            return Task.CompletedTask;
        }, work)));
    }
}
