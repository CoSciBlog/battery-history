using BatteryHistory.Application;
using BatteryHistory.Windows;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Serilog;

namespace BatteryHistory.Desktop;

public sealed partial class MainWindow
{
    internal bool SurfaceRequested(bool overlay) => _extras?.IsRequested(overlay) == true;

    internal void ToggleSurface(bool overlay) => _extras?.Toggle(overlay);

    internal void SaveSurfacePlacement(bool overlay, SurfacePreferences options)
    {
        try
        {
            var next = overlay ? ViewModel.Preferences with { Overlay = options } : ViewModel.Preferences with { Widget = options };
            _preferences.Save(next);
            ViewModel.Preferences = next;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Log.Warning("Floating window location could not be saved ({Type})", exception.GetType().Name);
        }
    }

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

    private void BuildSurfaceSettings(bool overlay)
    {
        var settings = overlay ? ViewModel.Preferences.Overlay : ViewModel.Preferences.Widget;
        var work = _pageWork!.Token;
        var profile = Picker(T("SurfaceProfile"), Enum.GetValues<SurfaceProfile>().Select(value => ViewModel.EnumText(value)), (int)settings.Profile);
        var theme = Picker(T("ThemeLabel"), Enum.GetValues<AppTheme>().Select(value => ViewModel.EnumText(value)), (int)settings.Theme);
        var anchor = Picker(T("SurfaceAnchor"), Enum.GetValues<SurfaceAnchor>().Select(value => ViewModel.EnumText(value)), (int)settings.Anchor);
        var displays = WindowDisplays.All();
        var monitorIndex = Array.FindIndex(displays, display => display.Id == settings.Monitor);
        var monitor = Picker(T("SurfaceMonitor"), new[] { T("PrimaryMonitor") }.Concat(displays.Select((display, index) =>
            ViewModel.Format("SurfaceMonitorRow", index + 1, display.Bounds.Right - display.Bounds.Left,
                display.Bounds.Bottom - display.Bounds.Top))), monitorIndex + 1);
        var width = Numeric("TooltipWidth", settings.Width, 180, 950);
        var height = Numeric("SurfaceHeight", settings.Height, 100, 950);
        var font = Numeric("TooltipFont", settings.FontSize, 11, 30);
        var opacity = Numeric("TooltipOpacity", settings.Opacity, 35, 100);
        var rate = Numeric("TooltipRefresh", settings.Seconds, 2, 120);
        var color = ColorEntry("SurfaceAccent", settings.Accent);
        var pinned = new CheckBox { Content = T("AlwaysOnTop"), IsChecked = settings.AlwaysOnTop, IsEnabled = !overlay };
        var click = new CheckBox { Content = T("ClickThrough"), IsChecked = settings.ClickThrough };
        var startup = new CheckBox { Content = T("StartSurface"), IsChecked = settings.StartVisible };
        var autoHide = new CheckBox { Content = T("HideOffline"), IsChecked = settings.HideWhenOffline };
        var hotkeys = new[] { 0, 8, 9, 10 };
        var key = Picker(T("OverlayShortcut"), hotkeys.Select(value => value == 0 ? T("None") : ViewModel.Format("OverlayKeyLabel", value)),
            Math.Max(0, Array.IndexOf(hotkeys, settings.Hotkey)));
        var selections = Enum.GetValues<SurfaceField>().Where(field => overlay ||
            field is not (SurfaceField.CpuTemperature or SurfaceField.GpuTemperature or SurfaceField.Ram or SurfaceField.Vram
                or SurfaceField.Fps or SurfaceField.FrameTime or SurfaceField.FpsPerWatt))
            .Select(field => (Field: field, Edit: new CheckBox { Content = ViewModel.EnumText(field), IsChecked = settings.CustomFields.Contains(field) }))
            .ToArray();
        var fields = Wrap(selections.Select(item => (FrameworkElement)item.Edit).ToArray());
        fields.Visibility = settings.Profile == SurfaceProfile.Custom ? Visibility.Visible : Visibility.Collapsed;
        profile.SelectionChanged += (_, _) => fields.Visibility = profile.SelectedIndex == (int)SurfaceProfile.Custom
            ? Visibility.Visible : Visibility.Collapsed;
        PageContent.Children.Add(Button(T("Back"), (_, _) => GoTo("Settings", force: true)));
        PageContent.Children.Add(Panel(Section(T("WindowBehavior"), Wrap(profile, theme, anchor, monitor, width, height, font, opacity, rate, color),
            Wrap(pinned, click, startup, autoHide), fields)));
        if (overlay)
        {
            PageContent.Children.Add(Section(T("OverlayShortcut"), key, Text(T("OverlayHelp"), secondary: true)));
            PageContent.Children.Add(Button(T("FpsSettings"), (_, _) => BuildPage("FpsSettings")));
        }
        var show = new Button { Content = T(SurfaceRequested(overlay) ? "HideSurface" : "ShowSurface") };
        show.Click += (_, _) =>
        {
            ToggleSurface(overlay);
            show.Content = T(SurfaceRequested(overlay) ? "HideSurface" : "ShowSurface");
        };
        PageContent.Children.Add(Wrap(show, Button(T("Save"), async (_, _) => await QueryAsync(_ =>
        {
            var monitorId = monitor.SelectedIndex is > 0 && monitor.SelectedIndex <= displays.Length
                ? displays[monitor.SelectedIndex - 1].Id : 0;
            var reset = settings.Monitor != monitorId || settings.Anchor != (SurfaceAnchor)anchor.SelectedIndex;
            var selectedFields = selections.Where(item => item.Edit.IsChecked == true).Select(item => item.Field).ToArray();
            if (selectedFields.Length == 0 && profile.SelectedIndex != (int)SurfaceProfile.Custom)
                selectedFields = settings.CustomFields;
            var next = settings with
            {
                Profile = (SurfaceProfile)profile.SelectedIndex, Theme = (AppTheme)theme.SelectedIndex,
                Anchor = (SurfaceAnchor)anchor.SelectedIndex, Monitor = monitorId, X = reset ? null : settings.X,
                Y = reset ? null : settings.Y, Width = Integer(width), Height = Integer(height), FontSize = Integer(font),
                Opacity = Integer(opacity), Seconds = Integer(rate), Accent = color.Text,
                AlwaysOnTop = overlay || pinned.IsChecked == true, ClickThrough = click.IsChecked == true,
                StartVisible = startup.IsChecked == true, HideWhenOffline = autoHide.IsChecked == true,
                CustomFields = selectedFields, Hotkey = hotkeys[Math.Max(0, key.SelectedIndex)]
            };
            if (!next.IsValid())
                Notice(InfoBarSeverity.Warning, T("InvalidSettings"));
            else
            {
                var full = overlay ? ViewModel.Preferences with { Overlay = next } : ViewModel.Preferences with { Widget = next };
                _preferences.Save(full);
                ViewModel.Preferences = full;
                _extras?.Configure();
                var unavailable = overlay && next.Hotkey != 0 && _extras?.ShortcutAvailable == false;
                Notice(unavailable ? InfoBarSeverity.Warning : InfoBarSeverity.Success,
                    T(unavailable ? "OverlayShortcutBusy" : "Saved"));
            }
            return Task.CompletedTask;
        }, work))));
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
        PageContent.Children.Add(Button(T("Back"), (_, _) => GoTo("Settings", force: true)));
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
