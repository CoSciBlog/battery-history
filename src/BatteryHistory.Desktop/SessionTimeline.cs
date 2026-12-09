using BatteryHistory.Domain;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace BatteryHistory.Desktop;

internal sealed class SessionTimeline : UserControl
{
    private const double BarHeight = 12;
    private readonly ShellViewModel _model;
    private readonly Func<EnergySession, string> _phaseLabel;
    private readonly ListView _list;
    private readonly Grid _header;
    private readonly TextBlock[] _ticks;
    private Row[] _rows = [];
    private DateTimeOffset _start;
    private DateTimeOffset _end;

    internal SessionTimeline(ShellViewModel model, Func<EnergySession, string> phaseLabel, Action<Guid> openSession)
    {
        _model = model;
        _phaseLabel = phaseLabel;
        _list = new ListView { MaxHeight = 510, SelectionMode = ListViewSelectionMode.None, IsItemClickEnabled = true };
        var itemStyle = new Style(typeof(ListViewItem));
        itemStyle.Setters.Add(new Setter(HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
        itemStyle.Setters.Add(new Setter(PaddingProperty, new Thickness(0)));
        _list.ItemContainerStyle = itemStyle;
        _list.ItemClick += (_, args) =>
        {
            if (args.ClickedItem is Grid { Tag: Guid id })
                openSession(id);
        };

        _header = TimelineGrid();
        _header.Visibility = Visibility.Collapsed;
        var scale = new Grid();
        _ticks = new TextBlock[3];
        for (var index = 0; index < _ticks.Length; index++)
        {
            var alignment = index switch { 0 => TextAlignment.Left, 1 => TextAlignment.Center, _ => TextAlignment.Right };
            var tick = new TextBlock { FontSize = 12, TextAlignment = alignment, TextWrapping = TextWrapping.Wrap };
            scale.ColumnDefinitions.Add(new ColumnDefinition());
            Grid.SetColumn(tick, index);
            scale.Children.Add(tick);
            _ticks[index] = tick;
        }
        var axis = new StackPanel { Spacing = 4, Children = { scale,
            new Border { Height = 1, Background = (Brush)Microsoft.UI.Xaml.Application.Current.Resources["CardStrokeColorDefaultBrush"] } } };
        Grid.SetColumn(axis, 1);
        _header.Children.Add(axis);
        AutomationProperties.SetName(scale, model.Text("SessionTimeline"));
        Content = new StackPanel { Spacing = 4, Children = { _header, _list } };
        ActualThemeChanged += (_, _) =>
        {
            foreach (var row in _rows)
                ApplyColor(row);
        };
    }

    internal void Update(IEnumerable<EnergySession> sessions)
    {
        _rows = sessions.Select(CreateRow).ToArray();
        _list.ItemsSource = _rows.Select(row => row.Root).ToArray();
        _header.Visibility = _rows.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (_rows.Length > 0)
            UpdateScale();
    }

    internal void UpdateActive(EnergySession? active)
    {
        if (active is null || _rows.FirstOrDefault(row => row.Session.Id == active.Id && row.Session.EndedAt is null) is not { } current ||
            current.Session.ElapsedSeconds == active.ElapsedSeconds && current.Session.EndPercent == active.EndPercent)
            return;

        current.Session = active;
        UpdateText(current);
        UpdateScale();
    }

    private Row CreateRow(EnergySession session)
    {
        var root = TimelineGrid();
        root.Tag = session.Id;
        var heading = new TextBlock { TextWrapping = TextWrapping.Wrap, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };
        var times = new TextBlock { TextWrapping = TextWrapping.Wrap };
        var battery = new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap };
        root.Children.Add(new StackPanel { Margin = new(0, 7, 0, 7), Spacing = 2, Children = { heading, times, battery } });

        var track = new Canvas { Height = BarHeight, VerticalAlignment = VerticalAlignment.Center };
        var bar = new Border { Height = BarHeight, CornerRadius = new(3) };
        track.Children.Add(bar);
        Grid.SetColumn(track, 1);
        root.Children.Add(track);

        var row = new Row(root, heading, times, battery, track, bar) { Session = session };
        track.SizeChanged += (_, _) => PositionBar(row);
        UpdateText(row);
        ApplyColor(row);
        return row;
    }

    private void UpdateText(Row row)
    {
        var item = row.Session;
        var start = _model.Time(item.StartedAt, includeDay: true, includeSeconds: true);
        var end = item.EndedAt is DateTimeOffset ended
            ? _model.Time(ended, includeDay: ended.LocalDateTime.Date != item.StartedAt.LocalDateTime.Date, includeSeconds: true)
            : _model.Text("Ongoing");
        var duration = _model.Duration(item.ElapsedSeconds);
        row.Heading.Text = $"{_phaseLabel(item)} · {duration}";
        row.Times.Text = $"{start} – {end}";
        row.Battery.Visibility = item.StartPercent.HasValue || item.EndPercent.HasValue ? Visibility.Visible : Visibility.Collapsed;
        row.Battery.Text = _model.Format("SessionBatteryRow", _model.Number(item.StartPercent, "%"), _model.Number(item.EndPercent, "%"));
        var tooltip = $"{row.Heading.Text}{Environment.NewLine}{row.Times.Text}";
        AutomationProperties.SetName(row.Root, tooltip);
        ToolTipService.SetToolTip(row.Root, tooltip);
    }

    private void UpdateScale()
    {
        _start = _rows.Min(row => Start(row.Session));
        _end = _rows.Max(row => End(row.Session));
        if (_end == _start)
            _start = new DateTimeOffset(Math.Max(0, _end.UtcTicks - TimeSpan.TicksPerMinute), TimeSpan.Zero);
        var span = _end - _start;
        var includeDay = _start.LocalDateTime.Date != _end.LocalDateTime.Date;
        var includeSeconds = span < TimeSpan.FromMinutes(2);
        _ticks[0].Text = _model.Time(_start, includeDay, includeSeconds);
        _ticks[1].Text = _model.Time(_start.AddTicks(span.Ticks / 2), includeDay, includeSeconds);
        _ticks[2].Text = _model.Time(_end, includeDay, includeSeconds);
        foreach (var row in _rows)
            PositionBar(row);
    }

    private void PositionBar(Row row)
    {
        var width = row.Track.ActualWidth;
        var span = Math.Max(1, (_end - _start).Ticks);
        var left = (Start(row.Session) - _start).Ticks / (double)span * width;
        var length = (End(row.Session) - Start(row.Session)).Ticks / (double)span * width;
        if (length < 3)
        {
            length = Math.Min(3, width);
            left = Math.Clamp(left - length / 2, 0, width - length);
        }
        Canvas.SetLeft(row.Bar, left);
        row.Bar.Width = length;
    }

    private void ApplyColor(Row row)
    {
        var dark = ActualTheme == ElementTheme.Dark;
        var color = row.Session.GetPhase() switch
        {
            SessionPhase.Charging => dark ? 0x5DD6BCu : 0x087B68u,
            SessionPhase.OnBattery => dark ? 0x75B8FFu : 0x255BA7u,
            SessionPhase.OnMains => dark ? 0x9CC0D8u : 0x446F89u,
            SessionPhase.Sleeping or SessionPhase.ModernStandby => dark ? 0xB3ADFFu : 0x634BB5u,
            SessionPhase.Hibernate => dark ? 0xD6A9E9u : 0x8952A1u,
            _ => dark ? 0xB7BBBEu : 0x626971u
        };
        row.Bar.Background = new SolidColorBrush(global::Windows.UI.Color.FromArgb(255,
            (byte)(color >> 16), (byte)(color >> 8), (byte)color));
    }

    private static Grid TimelineGrid()
    {
        var grid = new Grid { Margin = new(12, 0, 12, 0), ColumnSpacing = 16 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new(2, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new(3, GridUnitType.Star) });
        return grid;
    }

    private static DateTimeOffset Start(EnergySession session) =>
        session.EndedAt is { } end && end < session.StartedAt ? end : session.StartedAt;

    private static DateTimeOffset End(EnergySession session)
    {
        if (session.EndedAt is { } end)
            return end < session.StartedAt ? session.StartedAt : end;
        var start = session.StartedAt.ToUniversalTime();
        return session.ElapsedSeconds > 0 && session.ElapsedSeconds < (DateTimeOffset.MaxValue - start).TotalSeconds
            ? start.AddSeconds(session.ElapsedSeconds) : start;
    }

    private sealed record Row(Grid Root, TextBlock Heading, TextBlock Times, TextBlock Battery, Canvas Track, Border Bar)
    {
        internal required EnergySession Session { get; set; }
    }
}
