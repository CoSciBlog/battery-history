using BatteryHistory.Application;
using BatteryHistory.Contracts;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace BatteryHistory.Desktop;

public sealed partial class MainWindow
{
    private void BuildSettings()
    {
        PageContent.Children.Add(PageMenu("MoreSettings", "TraySettings", "NotificationSettings", "ReportsAndBackups", "AdvancedSettings"));
        var preferences = ViewModel.Preferences;
        var theme = Picker(T("ThemeLabel"), Enum.GetValues<AppTheme>().Select(value => ViewModel.EnumText(value)), (int)preferences.Theme);
        var language = Picker(T("Language"), [T("UseWindows"), "Deutsch", "English"],
            preferences.Language == "de-DE" ? 1 : preferences.Language == "en-US" ? 2 : 0);
        var chart = Picker(T("ChartType"), Enum.GetValues<ChartDisplay>().Select(value => ViewModel.EnumText(value)), (int)preferences.ChartDisplay);
        var close = new CheckBox { Content = T("CloseToTray"), IsChecked = preferences.CloseToTray };
        var hidden = new CheckBox { Content = T("StartHidden"), IsChecked = preferences.StartHidden };
        var startup = new CheckBox { Content = T("Autostart"), IsEnabled = _autostart.Available };
        try { startup.IsChecked = startup.IsEnabled && _autostart.Enabled; }
        catch (UnauthorizedAccessException) { startup.IsEnabled = false; }
        var initialStartup = startup.IsChecked == true;
        var work = _pageWork!.Token;

        PageContent.Children.Add(Panel(Section(T("Appearance"), Wrap(language, theme, chart))));
        PageContent.Children.Add(Panel(Section(T("WindowBehavior"), hidden, close, startup)));
        PageContent.Children.Add(Button(T("Save"), async (_, _) => await QueryAsync(_ =>
        {
            var next = preferences with
            {
                Theme = (AppTheme)theme.SelectedIndex,
                Language = language.SelectedIndex switch { 1 => "de-DE", 2 => "en-US", _ => "" },
                CloseToTray = close.IsChecked == true,
                StartHidden = hidden.IsChecked == true,
                ChartDisplay = (ChartDisplay)chart.SelectedIndex
            };
            if (SaveDesktopPreferences(next))
            {
                var enableStartup = startup.IsChecked == true;
                if (startup.IsEnabled && initialStartup != enableStartup)
                    _autostart.Set(enableStartup);
                GoTo("Settings", force: true);
                Notice(InfoBarSeverity.Success, T("Saved"));
            }
            return Task.CompletedTask;
        }, work)));
        AddUpdateSettings(work);
    }

    private void BuildTraySettings()
    {
        var preferences = ViewModel.Preferences;
        var display = Picker(T("TrayDisplay"), Enum.GetValues<TrayDisplay>().Select(value => ViewModel.EnumText(value)),
            (int)preferences.TrayDisplay);
        var warning = Numeric("WarningPercent", preferences.WarningPercent, 0, 100);
        var critical = Numeric("CriticalPercent", preferences.CriticalPercent, 0, 100);
        var normalColor = ColorEntry("NormalColor", preferences.NormalColor);
        var warningColor = ColorEntry("WarningColor", preferences.WarningColor);
        var criticalColor = ColorEntry("CriticalColor", preferences.CriticalColor);
        var rich = new CheckBox { Content = T("RichTooltip"), IsChecked = preferences.RichTooltip };
        var hover = Numeric("TooltipDelay", preferences.TooltipDelay, 150, 1500);
        var tdp = Numeric("TrayCpuTdpSetting", preferences.CpuTdpWatts, 0, 1000);
        var work = _pageWork!.Token;

        PageContent.Children.Add(Panel(Section(T("TrayDisplay"), Wrap(display, warning, critical),
            Wrap(normalColor, warningColor, criticalColor))));
        PageContent.Children.Add(Panel(Section(T("TrayTooltip"), rich, hover, tdp)));
        PageContent.Children.Add(Button(T("Save"), async (_, _) => await QueryAsync(_ =>
        {
            var next = preferences with
            {
                TrayDisplay = (TrayDisplay)display.SelectedIndex,
                WarningPercent = Integer(warning),
                CriticalPercent = Integer(critical),
                NormalColor = normalColor.Text,
                WarningColor = warningColor.Text,
                CriticalColor = criticalColor.Text,
                RichTooltip = rich.IsChecked == true,
                TooltipDelay = Integer(hover),
                CpuTdpWatts = tdp.Value
            };
            if (SaveDesktopPreferences(next))
            {
                GoTo("TraySettings", force: true);
                Notice(InfoBarSeverity.Success, T("Saved"));
            }
            return Task.CompletedTask;
        }, work)));
    }

    private bool SaveDesktopPreferences(DesktopPreferences next)
    {
        if (!next.IsValid())
        {
            Notice(InfoBarSeverity.Warning, T("InvalidSettings"));
            return false;
        }
        _preferences.Save(next);
        var relocalize = next.Language != ViewModel.Preferences.Language && !_cultureOverridden;
        ViewModel.Preferences = next;
        ApplyTheme();
        if (relocalize)
        {
            ViewModel.UpdateLanguage();
            ViewModel.UpdateStatus();
            BuildNavigation();
        }
        _tray?.PreferencesChanged();
        return true;
    }

    private void BuildAdvancedSettings()
    {
        PageContent.Children.Add(Panel(Section(T("RecordingSettings"), Wrap(PageButton("RecordingSettings"), PageButton("DeviceSettings")))));
        PageContent.Children.Add(Panel(Section(T("SupportAndConnections"),
            Wrap(PageButton("LocalApiSettings"), PageButton("Diagnostics"), PageButton("About")))));
    }

    private void BuildRecordingSettings()
    {
        var sample = Numeric("SampleSeconds", ViewModel.Overview?.Recording.SampleSeconds ?? 5, 1, 300);
        var paused = new CheckBox { Content = T("PauseRecording"), IsChecked = ViewModel.Overview?.Recording.Paused ?? false };
        var work = _pageWork!.Token;
        PageContent.Children.Add(Panel(Section(T("RecordingSettings"), Text(T("RecordingHelp"), secondary: true), Wrap(sample, paused),
            Button(T("SaveRecording"), async (_, _) => await QueryAsync(async token =>
            {
                if (Integer(sample) is < 1 or > 300)
                {
                    Notice(InfoBarSeverity.Warning, T("InvalidSettings"));
                    return;
                }
                await SaveRecordingAsync(new(paused.IsChecked == true, Integer(sample)), token);
                await PollAsync();
                Notice(InfoBarSeverity.Success, T("Saved"));
            }, work)))));
    }

    private TextBox ColorEntry(string label, string value) =>
        new() { Header = T(label), Text = value, PlaceholderText = "#2D9B6F", MaxLength = 7 };

    private static int Integer(NumberBox box) => double.IsFinite(box.Value) ? (int)box.Value : -1;
}
