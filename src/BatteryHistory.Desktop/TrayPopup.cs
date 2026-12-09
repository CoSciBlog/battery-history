using BatteryHistory.Application;
using BatteryHistory.Windows;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using global::Windows.Foundation;

namespace BatteryHistory.Desktop;

internal sealed class TrayPopup : Window
{
    private readonly ShellViewModel _model;
    private readonly NotificationArea _tray;
    private readonly nint _handle;
    private readonly DispatcherQueueTimer _timer;
    private readonly StackPanel _content = new() { Spacing = 5, Padding = new(12) };
    private readonly TextBlock[] _rows = [new(), new(), new(), new()];
    private readonly Button _openDashboard = new();
    private ScreenRectangle _icon;
    private ScreenRectangle _work;
    private double _scale;
    private bool _passive;
    private DateTimeOffset _left;
    private DateTimeOffset _opened;

    internal TrayPopup(ShellViewModel model, NotificationArea tray, MainWindow main)
    {
        _model = model;
        _tray = tray;
        _handle = WinRT.Interop.WindowNative.GetWindowHandle(this);
        Title = model.Text("AppTitle");
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.SetBorderAndTitleBar(false, false);
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
        }
        AppWindow.IsShownInSwitchers = false;

        foreach (var row in _rows)
        {
            row.TextWrapping = TextWrapping.Wrap;
            _content.Children.Add(row);
        }
        _openDashboard.Content = model.Text("Dashboard");
        _openDashboard.Click += (_, _) => { Hide(); main.ShowPage("Dashboard"); };
        _content.Children.Add(_openDashboard);

        Content = new ScrollViewer
        {
            Content = _content,
            Background = (Brush)Microsoft.UI.Xaml.Application.Current.Resources["ApplicationPageBackgroundThemeBrush"],
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };

        _timer = DispatcherQueue.CreateTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(220);
        _timer.Tick += (_, _) => CheckPointer();
        Closed += (_, _) => _timer.Stop();
        Activated += (_, args) =>
        {
            if (IsOpen && !_passive && args.WindowActivationState == WindowActivationState.Deactivated)
                Hide();
        };
        ((UIElement)Content).KeyDown += (_, args) =>
        {
            if (args.Key == global::Windows.System.VirtualKey.Escape)
            {
                args.Handled = true;
                Hide();
            }
        };
    }

    internal bool IsOpen { get; private set; }

    internal void Show(bool passive)
    {
        if (IsOpen && !_passive && passive || !_tray.TryGetPlacement(out _icon, out _work))
            return;

        _passive = passive;
        _opened = DateTimeOffset.UtcNow;
        _left = default;
        _content.RequestedTheme = _model.Preferences.Theme switch
        {
            AppTheme.Dark => ElementTheme.Dark, AppTheme.Light => ElementTheme.Light, _ => ElementTheme.Default
        };
        _openDashboard.Visibility = passive ? Visibility.Collapsed : Visibility.Visible;

        NotificationArea.SetPopupStyle(_handle, passive, 100);
        NotificationArea.PlacePopup(_handle, _icon.CenterX, _icon.CenterY, 20, 20);
        _scale = NotificationArea.Dpi(_handle) / 96d;
        IsOpen = true;
        SetRows(_model.TraySummaryRows());
        Position();
        AppWindow.Show(activateWindow: !passive);
        if (!passive)
            Activate();
        _timer.Start();
    }

    internal void Hide()
    {
        if (!IsOpen)
            return;
        IsOpen = false;
        _timer.Stop();
        AppWindow.Hide();
    }

    internal void UpdateRows(string[] rows)
    {
        if (IsOpen && SetRows(rows))
            Position();
    }

    private bool SetRows(string[] rows)
    {
        var changed = false;
        for (var index = 0; index < _rows.Length; index++)
        {
            if (_rows[index].Text == rows[index])
                continue;
            _rows[index].Text = rows[index];
            changed = true;
        }
        return changed;
    }

    private void Position()
    {
        var width = Math.Max(1, Math.Min((int)Math.Ceiling(270 * _scale), _work.Width - 12));
        _content.Measure(new Size(width / _scale, double.PositiveInfinity));
        var height = Math.Max(1, Math.Min((int)Math.Ceiling(_content.DesiredSize.Height * _scale), _work.Height - 12));
        var above = _icon.Top - _work.Top;
        var below = _work.Bottom - _icon.Bottom;
        var x = _icon.CenterX - width / 2;
        var y = above >= below ? _icon.Top - height - 4 : _icon.Bottom + 4;
        if (above < height && below < height)
        {
            x = _icon.Left - _work.Left >= _work.Right - _icon.Right ? _icon.Left - width - 4 : _icon.Right + 4;
            y = _icon.CenterY - height / 2;
        }
        x = Math.Clamp(x, _work.Left + 4, Math.Max(_work.Left + 4, _work.Right - width - 4));
        y = Math.Clamp(y, _work.Top + 4, Math.Max(_work.Top + 4, _work.Bottom - height - 4));
        NotificationArea.PlacePopup(_handle, x, y, width, height);
    }

    private void CheckPointer()
    {
        if (!IsOpen || !_passive)
            return;

        var cursor = NotificationArea.Cursor();
        var inside = _icon.Contains(cursor.X, cursor.Y) || NotificationArea.WindowBounds(_handle).Contains(cursor.X, cursor.Y);
        var now = DateTimeOffset.UtcNow;
        if (inside)
            _left = default;
        else if (_left == default)
            _left = now;
        else if (now - _left > TimeSpan.FromMilliseconds(460) && now - _opened > TimeSpan.FromMilliseconds(550))
            Hide();
    }
}
