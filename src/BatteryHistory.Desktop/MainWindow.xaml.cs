using System.Reflection;
using BatteryHistory.Application;
using BatteryHistory.Contracts;
using BatteryHistory.Domain;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Serilog;

namespace BatteryHistory.Desktop;

public sealed partial class MainWindow : Window, IDisposable
{
    private readonly CancellationTokenSource _lifetime = new();
    private readonly DesktopPreferenceStore _preferences;
    private readonly DesktopAutostart _autostart;
    private readonly DispatcherQueueTimer _timer;
    private readonly bool _smokeTest;
    private CancellationTokenSource? _pageWork;
    private CancellationTokenSource? _query;
    private TrayController? _tray;
    private DesktopNotifications? _notifications;
    private string _page = "Dashboard";
    private string? _backPage;
    private bool _ready;
    private bool _syncingNavigation;
    private bool _quitting;
    private bool _disposed;
    private bool _polling;
    private bool _showing = true;
    private Action? _renderLive;
    private Func<CancellationToken, Task>? _refreshVisible;
    private readonly bool _cultureOverridden;

    public ShellViewModel ViewModel { get; }

    private readonly LocalCompanions _companions;

    public MainWindow(ShellViewModel viewModel, DesktopPreferenceStore preferences, DesktopAutostart autostart, LocalCompanions companions)
    {
        ViewModel = viewModel;
        _preferences = preferences;
        _autostart = autostart;
        _companions = companions;
        var arguments = Environment.GetCommandLineArgs();
        _smokeTest = arguments.Contains("--smoke-test");
        _cultureOverridden = arguments.Contains("--german") || arguments.Contains("--english");
        InitializeComponent();
        Title = T("AppTitle");
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "BatteryHistory.ico"));
        ApplyTheme();
        BuildNavigation();
        _timer = DispatcherQueue.CreateTimer();
        _timer.Interval = TimeSpan.FromSeconds(5);
        _timer.Tick += async (_, _) => await PollAsync();
        AppWindow.Closing += (_, args) =>
        {
            if (_quitting)
                return;
            args.Cancel = true;
            if (ViewModel.Preferences.CloseToTray && _tray?.IsRegistered == true)
                HideMain();
            else
                Quit();
        };
        Closed += (_, _) => Dispose();
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _timer.Stop();
        _lifetime.Cancel();
        _query?.Cancel();
        _pageWork?.Cancel();
        _pageWork?.Dispose();
        _tray?.Dispose();
        _notifications?.Dispose();
        _lifetime.Dispose();
    }

    internal void Start(bool background, bool activate, Action<bool>? endSession)
    {
        _ready = true;
        if (!_smokeTest || Environment.GetCommandLineArgs().Contains("--verify-tray"))
        {
            _tray = new(this, ViewModel, endSession);
            if (!_smokeTest)
                _timer.Start();
        }
        if (!_smokeTest)
            _notifications = new(this, ViewModel);
        GoTo("Dashboard");
        if (!activate && (background || !_smokeTest && ViewModel.Preferences.StartHidden && _tray?.IsRegistered == true))
            HideMain();
        else
            Activate();
        if (!_smokeTest)
            _ = PollAsync();
    }

    private void BuildNavigation()
    {
        Navigation.MenuItems.Clear();
        Navigation.FooterMenuItems.Clear();
        foreach (var (key, glyph) in new (string, string)[]
        {
            ("Dashboard", "\uE80F"), ("History", "\uE81C"),
            ("Sessions", "\uEA37"), ("CurrentSession", "\uE916"), ("Batteries", "\uEBA0")
        })
            Navigation.MenuItems.Add(NavItem(key, glyph));
        Navigation.FooterMenuItems.Add(NavItem("Settings", "\uE713"));
        PaneAppTitle.Text = T("AppTitle");
        PaneVersion.Text = VersionLabel();
    }

    private string VersionLabel() => ViewModel.Format("Version", InstalledVersion() ?? T("Unknown"));

    private static string? InstalledVersion()
    {
        var assembly = typeof(MainWindow).Assembly;
        var buildVersion = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        return buildVersion?.Split('+', 2)[0] ?? assembly.GetName().Version?.ToString(3);
    }

    private NavigationViewItem NavItem(string key, string glyph) => new()
    {
        Content = T(key), Icon = new FontIcon { Glyph = glyph }, Tag = key
    };

    internal void ShowPage(string page)
    {
        ShowMain();
        GoTo(page);
    }

    internal void ShowMain()
    {
        _showing = true;
        AppWindow.Show();
        Activate();
        _ = PollAsync();
    }

    internal void HideMain()
    {
        _showing = false;
        AppWindow.Hide();
        _query?.Cancel();
    }

    internal void Quit()
    {
        if (_quitting || _disposed)
            return;
        _quitting = true;
        DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            Dispose();
            DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, Close);
        });
    }

    private void GoTo(string key, bool force = false)
    {
        var (section, parent) = key switch
        {
            "Statistics" or "Compare" or "EnergyAnalysis" or "Events" => ("History", "History"),
            "Health" or "PackComparison" or "Hardware" => ("Batteries", "Batteries"),
            "TraySettings" or "NotificationSettings" or "ReportsAndBackups" or "AdvancedSettings" => ("Settings", "Settings"),
            "DeviceSettings" or "LocalApiSettings" or "RecordingSettings" or "Diagnostics" or "About" => ("Settings", "AdvancedSettings"),
            _ => (key, (string?)null)
        };
        var item = Navigation.MenuItems.Concat(Navigation.FooterMenuItems).OfType<NavigationViewItem>()
            .FirstOrDefault(candidate => Equals(candidate.Tag, section));
        if (item is null)
            return;
        if (force || _page != key || !ReferenceEquals(item, Navigation.SelectedItem))
        {
            _syncingNavigation = true;
            try { Navigation.SelectedItem = item; }
            finally { _syncingNavigation = false; }
            SetBackPage(parent);
            BuildPage(key);
        }
    }

    private void NavigationInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        if (_ready && args.InvokedItemContainer is NavigationViewItem { Tag: string key })
            GoTo(key);
    }

    private void NavigationChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (_ready && !_syncingNavigation && args.SelectedItem is NavigationViewItem { Tag: string key })
            GoTo(key);
    }

    private void NavigationBackRequested(NavigationView sender, NavigationViewBackRequestedEventArgs args)
    {
        if (_backPage is { } page)
            GoTo(page);
    }

    private void SetBackPage(string? page)
    {
        _backPage = page;
        Navigation.IsBackEnabled = page is not null;
        Navigation.IsBackButtonVisible = page is null ? NavigationViewBackButtonVisible.Collapsed : NavigationViewBackButtonVisible.Visible;
    }

    private void BuildPage(string page)
    {
        _query?.Cancel();
        _pageWork?.Cancel();
        _pageWork?.Dispose();
        _pageWork = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        _page = page;
        ViewModel.PageTitle = T(page);
        _renderLive = null;
        _refreshVisible = null;
        _selectBattery = null;
        PageNotice.IsOpen = false;
        Busy.Visibility = Visibility.Collapsed;
        PageContent.Children.Clear();
        PageScroll.ChangeView(null, 0, null, disableAnimation: true);
        switch (page)
        {
            case "Dashboard": BuildDashboard(); break;
            case "History":
                PageContent.Children.Add(PageMenu("HistoryViews", "Statistics", "Compare", "EnergyAnalysis", "Events"));
                BuildHistoryPage(HistoryMetric.Percent);
                break;
            case "Compare": BuildSessionComparisons(); break;
            case "PackComparison": BuildHistoryPage(HistoryMetric.Percent, compare: true); break;
            case "Statistics": BuildAnalysisPage(statistics: true); break;
            case "EnergyAnalysis": BuildAnalysisPage(statistics: false); break;
            case "Health": BuildHistoryPage(HistoryMetric.Health); break;
            case "Sessions": BuildSessions(); break;
            case "CurrentSession": BuildCurrentSession(); break;
            case "Events": BuildEvents(); break;
            case "Batteries":
                PageContent.Children.Add(Wrap(PageButton("Health"), PageButton("PackComparison"), PageButton("Hardware")));
                BuildBatteries();
                break;
            case "Hardware": BuildHardware(settingsOnly: false); break;
            case "DeviceSettings": BuildHardware(settingsOnly: true); break;
            case "Settings": BuildSettings(); break;
            case "TraySettings": BuildTraySettings(); break;
            case "AdvancedSettings": BuildAdvancedSettings(); break;
            case "RecordingSettings": BuildRecordingSettings(); break;
            case "NotificationSettings": BuildNotificationSettings(); break;
            case "LocalApiSettings": BuildLocalApiSettings(); break;
            case "ReportsAndBackups": BuildReportsAndBackups(); break;
            case "Diagnostics": BuildDiagnostics(); break;
            case "About": BuildAbout(); break;
        }
    }

    private Button PageButton(string page) => Button(T(page), (_, _) => GoTo(page));

    private DropDownButton PageMenu(string label, params string[] pages)
    {
        var menu = new MenuFlyout();
        foreach (var page in pages)
        {
            var item = new MenuFlyoutItem { Text = T(page) };
            item.Click += (_, _) => GoTo(page);
            menu.Items.Add(item);
        }
        return new() { Content = T(label), Flyout = menu };
    }

    private async Task PollAsync()
    {
        if (_polling || _quitting || _disposed || _lifetime.IsCancellationRequested)
            return;
        _polling = true;
        var token = _lifetime.Token;
        try
        {
            var wasConnected = ViewModel.ConnectionError is null && ViewModel.Overview is not null;
            var oldError = ViewModel.ConnectionError;
            var oldFrame = ViewModel.Overview?.Live?.Utc;
            await ViewModel.RefreshAsync(token);
            token.ThrowIfCancellationRequested();
            var isConnected = ViewModel.ConnectionError is null && ViewModel.Overview is not null;
            if (isConnected)
                StoreDashboardPower(ViewModel.Overview?.Live);
            _tray?.Update();
            if (_notifications is { } notifications)
                _ = notifications.UpdateAsync(token);
            var changed = oldFrame != ViewModel.Overview?.Live?.Utc || wasConnected != isConnected ||
                oldError != ViewModel.ConnectionError;
            if (_showing && AppWindow.Presenter is not OverlappedPresenter { State: OverlappedPresenterState.Minimized })
            {
                if (changed || _page == "History")
                    _renderLive?.Invoke();
                if (changed && _refreshVisible is { } refresh && _pageWork is { } work && isConnected && _query is null)
                    await QueryAsync(refresh, work.Token, showProgress: false);
            }
        }
        catch (OperationCanceledException) { }
        finally { _polling = false; }
    }

    private async Task QueryAsync(Func<CancellationToken, Task> action, CancellationToken pageToken, bool showProgress = true)
    {
        _query?.Cancel();
        using var current = CancellationTokenSource.CreateLinkedTokenSource(pageToken);
        _query = current;
        Busy.Visibility = showProgress ? Visibility.Visible : Visibility.Collapsed;
        if (showProgress)
            PageNotice.IsOpen = false;
        try
        {
            await action(current.Token);
        }
        catch (OperationCanceledException) when (current.IsCancellationRequested) { }
        catch (CollectorUnavailableException exception) when (!current.IsCancellationRequested)
        {
            Notice(InfoBarSeverity.Warning, T("RequestFailed"), exception.Code);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or
            InvalidOperationException)
        {
            if (!current.IsCancellationRequested)
            {
                Log.Warning("Desktop operation failed ({ErrorType})", exception.GetType().Name);
                Notice(InfoBarSeverity.Error, T("ActionFailed"));
            }
        }
        finally
        {
            if (ReferenceEquals(_query, current))
            {
                _query = null;
                Busy.Visibility = Visibility.Collapsed;
            }
        }
    }

    internal Task SetPausedAsync(bool paused) => QueryAsync(async token =>
    {
        var seconds = ViewModel.Overview?.Recording.SampleSeconds ?? 5;
        await SaveRecordingAsync(new(paused, seconds), token);
        await PollAsync();
    }, _lifetime.Token);

    private Task<RecordingPreference> SaveRecordingAsync(RecordingPreference value, CancellationToken token) =>
        ViewModel.RequestAsync<RecordingPreference>(new(CollectorProtocol.Version, CollectorOperation.SetRecording,
            Recording: value), token);

    private void Notice(InfoBarSeverity severity, string title, string? detail = null)
    {
        PageNotice.Severity = severity;
        PageNotice.Title = title;
        PageNotice.Message = detail ?? "";
        PageNotice.IsOpen = true;
    }

    private void ApplyTheme() => ThemeRoot.RequestedTheme = ViewModel.Preferences.Theme switch
    {
        AppTheme.Dark => ElementTheme.Dark, AppTheme.Light => ElementTheme.Light, _ => ElementTheme.Default
    };

    private string T(string key) => ViewModel.Text(key);
    private string N(double? value, string unit = "") => ViewModel.Number(value, unit);
    private string Date(DateTimeOffset? value) => ViewModel.Date(value);
    private string Duration(double? seconds) => ViewModel.Duration(seconds);
    private static double? Peak(EnergySession? value) => value is null || value.PeakChargeW is null && value.PeakDischargeW is null
        ? null : Math.Max(value.PeakChargeW ?? 0, value.PeakDischargeW ?? 0);

    private static TextBlock Text(string text, string? style = null, bool secondary = false)
    {
        var block = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
        if (style is not null)
            block.Style = (Style)Microsoft.UI.Xaml.Application.Current.Resources[style];
        if (secondary)
            block.Foreground = (Brush)Microsoft.UI.Xaml.Application.Current.Resources["TextFillColorSecondaryBrush"];
        return block;
    }

    private static Border Panel(UIElement child) => new()
    {
        Child = child, Padding = new(16), CornerRadius = new(9), BorderThickness = new(1),
        Background = (Brush)Microsoft.UI.Xaml.Application.Current.Resources["CardBackgroundFillColorDefaultBrush"],
        BorderBrush = (Brush)Microsoft.UI.Xaml.Application.Current.Resources["CardStrokeColorDefaultBrush"]
    };

    private static ComboBox Picker(string label, IEnumerable<string> values, int index = 0)
    {
        var picker = new ComboBox { Header = label, ItemsSource = values.ToArray(), SelectedIndex = index, MaxWidth = 340 };
        AutomationProperties.SetName(picker, label);
        return picker;
    }

    private static Button Button(string label, RoutedEventHandler action)
    {
        var button = new Button { Content = label };
        button.Click += action;
        return button;
    }

    private static StackPanel Section(string heading, params UIElement[] children)
    {
        var panel = new StackPanel { Spacing = 8 };
        var text = Text(heading, "SubtitleTextBlockStyle");
        AutomationProperties.SetHeadingLevel(text, AutomationHeadingLevel.Level2);
        panel.Children.Add(text);
        foreach (var child in children)
            panel.Children.Add(child);
        return panel;
    }

    private static Grid Wrap(params FrameworkElement[] elements)
    {
        var grid = new Microsoft.UI.Xaml.Controls.Grid();
        foreach (var element in elements)
            grid.Children.Add(element);
        grid.SizeChanged += (_, args) =>
        {
            var columns = Math.Clamp((int)(args.NewSize.Width / 194), 1, Math.Min(4, Math.Max(elements.Length, 1)));
            if (grid.ColumnDefinitions.Count == columns)
                return;
            grid.ColumnDefinitions.Clear();
            grid.RowDefinitions.Clear();
            grid.ColumnSpacing = 10;
            grid.RowSpacing = 10;
            for (var index = 0; index < columns; index++)
                grid.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
            for (var index = 0; index < elements.Length; index++)
            {
                if (index % columns == 0)
                    grid.RowDefinitions.Add(new() { Height = GridLength.Auto });
                Grid.SetColumn(elements[index], index % columns);
                Grid.SetRow(elements[index], index / columns);
                elements[index].HorizontalAlignment = HorizontalAlignment.Stretch;
            }
        };
        return grid;
    }

    private static Grid Cards(params (string Label, string Value)[] values) =>
        Wrap(values.Select(value => MakeCard(value.Label, Text(value.Value, "BodyStrongTextBlockStyle"))).ToArray());

    private static Border MakeCard(string label, TextBlock value) => Panel(new StackPanel
    {
        Spacing = 5, Children = { Text(label, secondary: true), value }
    });
}
