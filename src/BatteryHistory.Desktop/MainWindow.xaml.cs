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
    private DesktopExtras? _extras;
    private string _page = "Dashboard";
    private bool _ready;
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
        _extras?.Dispose();
        _lifetime.Dispose();
    }

    internal void Start()
    {
        _ready = true;
        if (!_smokeTest || Environment.GetCommandLineArgs().Contains("--verify-tray"))
        {
            _tray = new(this, ViewModel, _autostart);
            if (!_smokeTest)
                _timer.Start();
        }
        if (!_smokeTest || Environment.GetCommandLineArgs().Contains("--verify-surfaces"))
        {
            _extras = new(this, ViewModel);
            if (!_smokeTest)
                _extras.Start();
        }
        GoTo("Dashboard");
        if (!_smokeTest && ViewModel.Preferences.StartHidden && _tray?.IsRegistered == true)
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
            ("Dashboard", "\uE80F"), ("Live", "\uE9D9"), ("History", "\uE81C"), ("Sessions", "\uEA37"), ("Batteries", "\uEBA0"),
            ("ChargingHistory", "\uE945"), ("Health", "\uEB52"), ("Compare", "\uE9E9"), ("Statistics", "\uE9D2"),
            ("Hardware", "\uE950"), ("DeviceSettings", "\uE713"), ("Applications", "\uE71D"), ("EnergyAnalysis", "\uE9D9"),
            ("Benchmarks", "\uE9D2"),
            ("Events", "\uE7F4"), ("Diagnostics", "\uE956"), ("About", "\uE946")
        })
            Navigation.MenuItems.Add(NavItem(key, glyph));
        Navigation.FooterMenuItems.Add(NavItem("Settings", "\uE713"));
        Navigation.PaneTitle = T("AppTitle");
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
        var item = Navigation.MenuItems.Concat(Navigation.FooterMenuItems).OfType<NavigationViewItem>()
            .FirstOrDefault(candidate => Equals(candidate.Tag, key));
        if (item is null)
            return;
        if (force || ReferenceEquals(item, Navigation.SelectedItem))
            BuildPage(key);
        if (!ReferenceEquals(item, Navigation.SelectedItem))
            Navigation.SelectedItem = item;
    }

    private void NavigationChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (_ready && args.SelectedItem is NavigationViewItem { Tag: string key })
            BuildPage(key);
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
            case "Dashboard": BuildLivePage(dashboard: true); break;
            case "Live": BuildLivePage(dashboard: false); break;
            case "History": BuildHistoryPage(HistoryMetric.Percent); break;
            case "Compare": BuildSessionComparisons(); break;
            case "PackComparison": BuildHistoryPage(HistoryMetric.Percent, compare: true); break;
            case "Statistics": BuildAnalysisPage(statistics: true); break;
            case "EnergyAnalysis": BuildAnalysisPage(statistics: false); break;
            case "Health": BuildHistoryPage(HistoryMetric.Health); break;
            case "ChargingHistory": BuildSessions(SessionKind.Charging); break;
            case "Sessions": BuildSessions(SessionKind.All); break;
            case "Events": BuildEvents(); break;
            case "Batteries": BuildBatteries(); break;
            case "Hardware": BuildHardware(settingsOnly: false); break;
            case "DeviceSettings": BuildHardware(settingsOnly: true); break;
            case "Applications": BuildApplications(); break;
            case "Settings": BuildSettings(); break;
            case "WidgetSettings": BuildSurfaceSettings(false); break;
            case "OverlaySettings": BuildSurfaceSettings(true); break;
            case "NotificationSettings": BuildNotificationSettings(); break;
            case "FpsSettings": BuildFpsSettings(); break;
            case "LocalApiSettings": BuildLocalApiSettings(); break;
            case "ReportsAndBackups": BuildReportsAndBackups(); break;
            case "Benchmarks": BuildBenchmarks(); break;
            case "Diagnostics": BuildDiagnostics(); break;
            case "About": BuildAbout(); break;
        }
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
            var oldFrame = ViewModel.Overview?.Live?.Utc;
            await ViewModel.RefreshAsync(token);
            token.ThrowIfCancellationRequested();
            var isConnected = ViewModel.ConnectionError is null && ViewModel.Overview is not null;
            _tray?.Update();
            if (_extras is { } extras)
                _ = extras.UpdateAsync(token);
            if (_showing && AppWindow.Presenter is not OverlappedPresenter { State: OverlappedPresenterState.Minimized }
                && (oldFrame != ViewModel.Overview?.Live?.Utc || wasConnected != isConnected))
            {
                _renderLive?.Invoke();
                if (_refreshVisible is { } refresh && _pageWork is { } work && isConnected && _query is null)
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
        Wrap(values.Select(value => (FrameworkElement)Panel(new StackPanel
        {
            Spacing = 5, Children = { Text(value.Label, secondary: true), Text(value.Value, "BodyStrongTextBlockStyle") }
        })).ToArray());
}
