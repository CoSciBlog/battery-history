using BatteryHistory.Domain;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;

namespace BatteryHistory.Desktop;

internal sealed class SessionTimeline : UserControl
{
    internal static readonly TimeSpan Lookback = TimeSpan.FromHours(12);

    private readonly ShellViewModel _model;
    private readonly Func<SessionPhase, string> _phaseLabel;
    private readonly Action<Guid> _openSession;
    private readonly Canvas _track = new() { Height = 26 };
    private readonly StackPanel _chart = new() { Spacing = 6, Visibility = Visibility.Collapsed };
    private readonly TextBlock _empty = new() { Visibility = Visibility.Collapsed };
    private readonly TextBlock[] _ticks = [new(), new(), new()];
    private readonly RichTextBlock _legend = new() { FontSize = 12 };
    private Segment[] _segments = [];
    private Segment[] _visible = [];
    private SessionPhase[] _legendPhases = [];
    private DateTimeOffset _start;
    private DateTimeOffset _end;

    internal SessionTimeline(ShellViewModel model, Func<SessionPhase, string> phaseLabel, Action<Guid> openSession)
    {
        _model = model;
        _phaseLabel = phaseLabel;
        _openSession = openSession;
        _empty.Text = model.Text("NoRecentSessions");
        _empty.TextWrapping = TextWrapping.Wrap;
        var resources = Microsoft.UI.Xaml.Application.Current.Resources;
        _empty.Foreground = (Brush)resources["TextFillColorSecondaryBrush"];
        _legend.Foreground = _empty.Foreground;
        _chart.Children.Add(new Border
        {
            Background = (Brush)resources["ControlFillColorSecondaryBrush"],
            CornerRadius = new(4), Child = _track
        });
        var axis = new Grid { ColumnSpacing = 8 };
        for (var index = 0; index < _ticks.Length; index++)
        {
            var tick = _ticks[index];
            tick.FontSize = 12;
            tick.Foreground = _empty.Foreground;
            tick.TextWrapping = TextWrapping.Wrap;
            tick.TextAlignment = index switch { 0 => TextAlignment.Left, 1 => TextAlignment.Center, _ => TextAlignment.Right };
            axis.ColumnDefinitions.Add(new ColumnDefinition());
            Grid.SetColumn(tick, index);
            axis.Children.Add(tick);
        }
        _chart.Children.Add(axis);
        _chart.Children.Add(_legend);
        Content = new StackPanel { Children = { _chart, _empty } };
        AutomationProperties.SetName(_track, model.Text("SessionTimeline"));
        _track.SizeChanged += (_, _) => PositionBars();
        ActualThemeChanged += (_, _) =>
        {
            foreach (var segment in _segments)
                segment.Bar.Background = PhaseBrush(segment.Session.GetPhase());
            BuildLegend();
        };
    }

    internal void Update(IEnumerable<EnergySession> sessions, DateTimeOffset now)
    {
        _track.Children.Clear();
        _segments = sessions.OrderBy(Start).Select(session =>
        {
            var bar = new Border { Height = _track.Height, Background = PhaseBrush(session.GetPhase()) };
            var segment = new Segment(session, bar);
            bar.Tapped += (_, _) => _openSession(segment.Session.Id);
            SetBarLabel(segment);
            _track.Children.Add(bar);
            return segment;
        }).ToArray();
        Advance(now);
    }

    internal void Advance(DateTimeOffset now, EnergySession? active = null)
    {
        if (active is not null &&
            _segments.FirstOrDefault(segment => segment.Session.Id == active.Id && segment.Session.EndedAt is null) is { } current &&
            current.Session != active)
        {
            current.Session = active;
            SetBarLabel(current);
        }

        _end = now;
        var cutoff = now - Lookback;
        _visible = _segments.Where(segment =>
        {
            var start = Start(segment.Session);
            var end = End(segment.Session);
            var visible = start <= now && (end > cutoff || end == cutoff && start == end);
            segment.Bar.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            return visible;
        }).ToArray();
        var hasEntries = _visible.Length > 0;
        _chart.Visibility = hasEntries ? Visibility.Visible : Visibility.Collapsed;
        _empty.Visibility = hasEntries ? Visibility.Collapsed : Visibility.Visible;
        if (!hasEntries)
            return;

        _start = _visible.Min(segment => Start(segment.Session));
        if (_start < cutoff)
            _start = cutoff;
        var span = _end - _start;
        var includeDay = _start.LocalDateTime.Date != _end.LocalDateTime.Date;
        var includeSeconds = span < TimeSpan.FromMinutes(2);
        _ticks[0].Text = _model.Time(_start, includeDay, includeSeconds);
        _ticks[1].Text = span > TimeSpan.Zero ? _model.Time(_start.AddTicks(span.Ticks / 2), includeDay, includeSeconds) : "";
        _ticks[2].Text = span > TimeSpan.Zero ? _model.Time(_end, includeDay, includeSeconds) : "";
        var phases = _visible.Select(segment => segment.Session.GetPhase()).Distinct().Order().ToArray();
        if (!_legendPhases.SequenceEqual(phases))
        {
            _legendPhases = phases;
            BuildLegend();
        }
        PositionBars();
    }

    private void PositionBars()
    {
        var width = _track.ActualWidth;
        var span = Math.Max(1, (_end - _start).Ticks);
        foreach (var segment in _visible)
        {
            var start = Start(segment.Session);
            var end = End(segment.Session);
            var left = Math.Clamp((start - _start).Ticks / (double)span, 0, 1) * width;
            var right = Math.Clamp((end - _start).Ticks / (double)span, 0, 1) * width;
            var length = right - left;
            if (length < 3)
            {
                length = Math.Min(3, width);
                left = Math.Clamp(left - length / 2, 0, width - length);
            }
            Canvas.SetLeft(segment.Bar, left);
            segment.Bar.Width = length;
        }
    }

    private void SetBarLabel(Segment segment)
    {
        var session = segment.Session;
        var label = $"{_phaseLabel(session.GetPhase())} · {_model.Duration(session.ElapsedSeconds)}{Environment.NewLine}{_model.SessionTimes(session)}";
        if (session.Machine == MachinePowerState.Off)
            label += Environment.NewLine + _model.SessionBatteryRow(session);
        ToolTipService.SetToolTip(segment.Bar, label);
        AutomationProperties.SetName(segment.Bar, label);
    }

    private void BuildLegend()
    {
        var paragraph = new Paragraph();
        foreach (var phase in _legendPhases)
        {
            if (paragraph.Inlines.Count != 0)
                paragraph.Inlines.Add(new Run { Text = " " });
            paragraph.Inlines.Add(new Run { Text = "■", Foreground = PhaseBrush(phase) });
            paragraph.Inlines.Add(new Run { Text = "\u00A0" + _phaseLabel(phase) });
        }
        _legend.Blocks.Clear();
        _legend.Blocks.Add(paragraph);
    }

    private SolidColorBrush PhaseBrush(SessionPhase phase)
    {
        var dark = ActualTheme == ElementTheme.Dark;
        var color = phase switch
        {
            SessionPhase.Charging => dark ? 0x5DD6BCu : 0x087B68u,
            SessionPhase.OnBattery => dark ? 0x75B8FFu : 0x255BA7u,
            SessionPhase.OnMains => dark ? 0x9CC0D8u : 0x446F89u,
            SessionPhase.Sleeping => dark ? 0xB3ADFFu : 0x634BB5u,
            SessionPhase.ModernStandby => dark ? 0x7FE0E5u : 0x167382u,
            SessionPhase.Hibernate => dark ? 0xD6A9E9u : 0x8952A1u,
            SessionPhase.Awake => dark ? 0xF1BB75u : 0x9A590Cu,
            SessionPhase.Off => dark ? 0xB7BBBEu : 0x626971u,
            _ => dark ? 0xDF9BAAu : 0xA94F62u
        };
        return new(global::Windows.UI.Color.FromArgb(255, (byte)(color >> 16), (byte)(color >> 8), (byte)color));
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

    private sealed class Segment(EnergySession session, Border bar)
    {
        internal EnergySession Session { get; set; } = session;
        internal Border Bar { get; } = bar;
    }
}
