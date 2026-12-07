using BatteryHistory.Application;
using BatteryHistory.Contracts;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace BatteryHistory.Desktop;

public sealed partial class MainWindow
{
    private void BuildSettings()
    {
        PageContent.Children.Add(Wrap(Button(T("DesktopWidget"), (_, _) => BuildPage("WidgetSettings")),
            Button(T("GamingOverlay"), (_, _) => BuildPage("OverlaySettings")),
            Button(T("NotificationSettings"), (_, _) => BuildPage("NotificationSettings")),
            Button(T("LocalApiSettings"), (_, _) => BuildPage("LocalApiSettings")),
            Button(T("ReportsAndBackups"), (_, _) => BuildPage("ReportsAndBackups"))));
        var preferences = ViewModel.Preferences;
        var theme = Picker(T("ThemeLabel"), Enum.GetValues<AppTheme>().Select(value => ViewModel.EnumText(value)), (int)preferences.Theme);
        var language = Picker(T("Language"), [T("UseWindows"), "Deutsch", "English"],
            preferences.Language == "de-DE" ? 1 : preferences.Language == "en-US" ? 2 : 0);
        var chart = Picker(T("ChartType"), Enum.GetValues<ChartDisplay>().Select(value => ViewModel.EnumText(value)), (int)preferences.ChartDisplay);
        var close = new CheckBox { Content = T("CloseToTray"), IsChecked = preferences.CloseToTray };
        var hidden = new CheckBox { Content = T("StartHidden"), IsChecked = preferences.StartHidden };
        var startup = new CheckBox { Content = T("Autostart"), IsEnabled = _companions.Paths.PortableRoot is null };
        try { startup.IsChecked = startup.IsEnabled && DesktopAutostart.Enabled; }
        catch (UnauthorizedAccessException) { startup.IsEnabled = false; }
        var initialStartup = startup.IsChecked == true;
        var display = Picker(T("TrayDisplay"), Enum.GetValues<TrayDisplay>().Select(value => ViewModel.EnumText(value)),
            (int)preferences.TrayDisplay);
        var warning = Numeric("WarningPercent", preferences.WarningPercent, 0, 100);
        var critical = Numeric("CriticalPercent", preferences.CriticalPercent, 0, 100);
        var normalColor = ColorEntry("NormalColor", preferences.NormalColor);
        var warningColor = ColorEntry("WarningColor", preferences.WarningColor);
        var criticalColor = ColorEntry("CriticalColor", preferences.CriticalColor);
        var rich = new CheckBox { Content = T("RichTooltip"), IsChecked = preferences.RichTooltip };
        var groups = new CheckBox { Content = T("GroupTooltip"), IsChecked = preferences.GroupTooltip };
        var profile = Picker(T("TooltipProfile"), Enum.GetValues<TooltipProfile>().Select(value => ViewModel.EnumText(value)), (int)preferences.Profile);
        var font = Numeric("TooltipFont", preferences.TooltipFont, 11, 22);
        var width = Numeric("TooltipWidth", preferences.TooltipWidth, 250, 550);
        var height = Numeric("TooltipHeight", preferences.TooltipHeight, 240, 850);
        var hover = Numeric("TooltipDelay", preferences.TooltipDelay, 150, 1500);
        var refresh = Numeric("TooltipRefresh", preferences.TooltipRefresh, 5, 120);
        var minutes = Numeric("TooltipMinutes", preferences.TooltipMinutes, 5, 1440);
        var opacity = Numeric("TooltipOpacity", preferences.TooltipOpacity, 75, 100);
        var fields = new ListView { MaxHeight = 260, SelectionMode = ListViewSelectionMode.Single };
        var fieldChoices = preferences.CustomFields.Concat(Enum.GetValues<TooltipField>().Except(preferences.CustomFields)).ToList();
        var checkedFields = preferences.CustomFields.ToHashSet();
        var fieldsArea = new StackPanel { Spacing = 8 };
        var work = _pageWork!.Token;

        void DrawFields(int index = -1)
        {
            fields.Items.Clear();
            foreach (var field in fieldChoices)
            {
                var toggle = new CheckBox { Content = ViewModel.EnumText(field), IsChecked = checkedFields.Contains(field) };
                toggle.Click += (_, _) =>
                {
                    if (toggle.IsChecked == true)
                        checkedFields.Add(field);
                    else
                        checkedFields.Remove(field);
                };
                fields.Items.Add(new ListViewItem { Content = toggle });
            }
            fields.SelectedIndex = index;
        }

        void MoveField(int delta)
        {
            var index = fields.SelectedIndex;
            var at = index + delta;
            if (index < 0 || at < 0 || at >= fieldChoices.Count)
                return;
            (fieldChoices[index], fieldChoices[at]) = (fieldChoices[at], fieldChoices[index]);
            DrawFields(at);
        }

        fieldsArea.Children.Add(Text(T("TooltipFieldHelp"), secondary: true));
        fieldsArea.Children.Add(fields);
        fieldsArea.Children.Add(Wrap(Button(T("MoveUp"), (_, _) => MoveField(-1)), Button(T("MoveDown"), (_, _) => MoveField(1))));
        fieldsArea.Visibility = preferences.Profile == TooltipProfile.Custom ? Visibility.Visible : Visibility.Collapsed;
        profile.SelectionChanged += (_, _) => fieldsArea.Visibility = profile.SelectedIndex == (int)TooltipProfile.Custom
            ? Visibility.Visible : Visibility.Collapsed;
        DrawFields();

        var sample = Numeric("SampleSeconds", ViewModel.Overview?.Recording.SampleSeconds ?? 5, 1, 300);
        var paused = new CheckBox { Content = T("PauseRecording"), IsChecked = ViewModel.Overview?.Recording.Paused ?? false };
        var recordingHelp = Text(T("RecordingHelp"), secondary: true);

        PageContent.Children.Add(Panel(Section(T("Appearance"), Wrap(language, theme, chart))));
        PageContent.Children.Add(Panel(Section(T("WindowBehavior"), hidden, close, startup)));
        PageContent.Children.Add(Panel(Section(T("TrayDisplay"), Wrap(display, warning, critical),
            Wrap(normalColor, warningColor, criticalColor))));
        PageContent.Children.Add(Panel(Section(T("RichTooltip"), rich, groups, Wrap(profile, font, width, height, hover, refresh, minutes, opacity),
            fieldsArea)));
        PageContent.Children.Add(Button(T("SaveDesktop"), async (_, _) => await QueryAsync(token =>
        {
            var next = preferences with
            {
                Theme = (AppTheme)theme.SelectedIndex, Language = language.SelectedIndex switch { 1 => "de-DE", 2 => "en-US", _ => "" },
                CloseToTray = close.IsChecked == true, StartHidden = hidden.IsChecked == true, TrayDisplay = (TrayDisplay)display.SelectedIndex,
                ChartDisplay = (ChartDisplay)chart.SelectedIndex, WarningPercent = Integer(warning), CriticalPercent = Integer(critical),
                NormalColor = normalColor.Text, WarningColor = warningColor.Text, CriticalColor = criticalColor.Text,
                RichTooltip = rich.IsChecked == true, GroupTooltip = groups.IsChecked == true,
                Profile = (TooltipProfile)profile.SelectedIndex, CustomFields = fieldChoices.Where(checkedFields.Contains).ToArray(),
                TooltipFont = Integer(font), TooltipWidth = Integer(width), TooltipHeight = Integer(height),
                TooltipDelay = Integer(hover), TooltipRefresh = Integer(refresh), TooltipMinutes = Integer(minutes), TooltipOpacity = Integer(opacity)
            };
            if (!next.IsValid())
            {
                Notice(InfoBarSeverity.Warning, T("InvalidSettings"));
                return Task.CompletedTask;
            }
            _preferences.Save(next);
            if (startup.IsEnabled && initialStartup != (startup.IsChecked == true))
                if (startup.IsEnabled)
                    _autostart.Set(startup.IsChecked == true);
            var relocalize = next.Language != ViewModel.Preferences.Language && !_cultureOverridden;
            ViewModel.Preferences = next;
            ApplyTheme();
            _tray?.PreferencesChanged();
            if (relocalize)
            {
                ViewModel.UpdateLanguage();
                ViewModel.UpdateStatus();
                _ready = false;
                BuildNavigation();
                _ready = true;
            }
            GoTo("Settings", force: true);
            Notice(InfoBarSeverity.Success, T("Saved"));
            return Task.CompletedTask;
        }, work)));
        PageContent.Children.Add(Panel(Section(T("Collector"), recordingHelp, Wrap(sample, paused),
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
        PageContent.Children.Add(Section(T("Privacy"), Text(T("PrivacyBody")), Text(T("DiagnosticsBody"), secondary: true),
            Button(T("Diagnostics"), (_, _) => GoTo("Diagnostics")),
            Button(T("ManageTelemetry"), (_, _) => GoTo("DeviceSettings"))));
    }

    private TextBox ColorEntry(string label, string value) =>
        new() { Header = T(label), Text = value, PlaceholderText = "#2D9B87", MaxLength = 7 };

    private static int Integer(NumberBox box) => double.IsFinite(box.Value) ? (int)box.Value : -1;
}
