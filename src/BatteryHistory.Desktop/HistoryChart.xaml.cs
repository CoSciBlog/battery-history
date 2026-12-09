using BatteryHistory.Contracts;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.Measure;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using SkiaSharp;
using Windows.System;

namespace BatteryHistory.Desktop;

public sealed partial class HistoryChart : UserControl
{
    private Axis? _time;
    private HistoryWindow? _wheelRange;

    public HistoryChart()
    {
        InitializeComponent();
        Plot.AnimationsSpeed = TimeSpan.Zero;
        Plot.PointerWheelChanged += PlotPointerWheelChanged;
    }

    internal void Update(ShellViewModel model, HistoryMetric metric, HistoryWindow range, HistorySeries? series,
        ChartDisplay display, bool minimum, bool maximum, bool markers, bool compact = false,
        HistorySeries? comparison = null, string? comparisonName = null, bool includeMean = true, string? title = null)
        => UpdateCore(model, title ?? model.EnumText(metric), ShellViewModel.Unit(metric), metric == HistoryMetric.Percent,
            metric is HistoryMetric.ChargedWh or HistoryMetric.DischargedWh, range, series, display, minimum, maximum, markers,
            compact, comparison, comparisonName, includeMean);

    internal void UpdateHardware(ShellViewModel model, HardwareMetric metric, HistoryWindow range, HistorySeries? series,
        bool compact = false) => UpdateCore(model, model.EnumText(metric), HardwareMetrics.Unit(metric),
            HardwareMetrics.Unit(metric) == "%", false, range, series, ChartDisplay.Line, false, false, true, compact, null, null, true);

    private void UpdateCore(ShellViewModel model, string title, string unit, bool percentage, bool isEnergy, HistoryWindow range,
        HistorySeries? series, ChartDisplay display, bool minimum, bool maximum, bool markers, bool compact,
        HistorySeries? comparison, string? comparisonName, bool includeMean)
    {
        TitleText.Text = title;
        AutomationProperties.SetName(Plot, title);
        var points = series?.Points ?? [];
        var hasData = points.Length > 0 || comparison?.Points.Length > 0;
        Empty.Visibility = hasData ? Visibility.Collapsed : Visibility.Visible;
        Empty.Text = model.Text("NoMeasurements");
        Plot.Visibility = hasData ? Visibility.Visible : Visibility.Collapsed;
        _wheelRange = hasData && !compact ? range : null;
        Summary.Text = "";
        if (!hasData)
        {
            _time = null;
            Plot.Series = [];
            Plot.Sections = [];
            return;
        }

        var dark = ActualTheme == ElementTheme.Dark;
        var foreground = dark ? new SKColor(216, 224, 222) : new SKColor(50, 67, 64);
        var line = dark ? new SKColor(93, 214, 188) : new SKColor(8, 123, 104);
        var second = dark ? new SKColor(179, 173, 255) : new SKColor(99, 75, 181);
        var chartSeries = new List<ISeries>();
        var displayMode = isEnergy ? ChartDisplay.Bars : display;
        var mainName = model.Text(isEnergy ? "EnergyInBucket" : "Average");
        if (includeMean || isEnergy)
            chartSeries.Add(MakeSeries(points, point => point.Mean, mainName, line, displayMode));
        if (minimum && !isEnergy)
            chartSeries.Add(MakeSeries(points, point => point.Minimum, model.Text("Minimum"), second, ChartDisplay.Line));
        if (maximum && !isEnergy)
            chartSeries.Add(MakeSeries(points, point => point.Maximum, model.Text("Maximum"),
                new SKColor(193, 103, 44), ChartDisplay.Line));
        if (comparison is not null)
            chartSeries.Add(MakeSeries(comparison.Points, point => point.Mean, comparisonName ?? model.Text("Compare"),
                minimum ? new SKColor(13, 135, 174) : second, ChartDisplay.Line));

        Plot.Series = chartSeries;
        Plot.ZoomMode = compact ? ZoomAndPanMode.None : ZoomAndPanMode.PanX;
        Plot.LegendPosition = compact || chartSeries.Count == 1 ? LegendPosition.Hidden : LegendPosition.Bottom;
        Plot.LegendTextPaint = new SolidColorPaint(foreground);
        Plot.TooltipTextPaint = new SolidColorPaint(foreground);
        Plot.TooltipBackgroundPaint = new SolidColorPaint(dark ? new SKColor(43, 48, 47) : SKColors.White);
        Plot.TooltipPosition = compact ? TooltipPosition.Hidden : TooltipPosition.Auto;
        Plot.Sections = markers && series is not null ? series.Markers
            .Where(marker => (marker.End ?? marker.At) >= range.Start && marker.At < range.End)
            .Select(marker => new RectangularSection
        {
            Xi = Math.Max(range.Start.ToUnixTimeMilliseconds(), marker.At.ToUnixTimeMilliseconds()),
            Xj = Math.Min(range.End.ToUnixTimeMilliseconds(), marker.End?.ToUnixTimeMilliseconds()
                ?? marker.At.ToUnixTimeMilliseconds()),
            Fill = marker.Kind switch
            {
                "Gap" => new SolidColorPaint(new SKColor(174, 87, 42, 42)),
                "ChargingPhase" => new SolidColorPaint(line.WithAlpha(15)),
                "DischargingPhase" => new SolidColorPaint(second.WithAlpha(14)), _ => null
            },
            Stroke = marker.Kind is "ChargingPhase" or "DischargingPhase" ? null
                : new SolidColorPaint(marker.Kind == "Gap" ? new SKColor(174, 87, 42, 100) : line.WithAlpha(95), 1)
        }).ToArray() : [];
        var includeDay = (range.End - range.Start).TotalHours >= 20;
        _time = new Axis
        {
            MinLimit = range.Start.ToUnixTimeMilliseconds(),
            MaxLimit = range.End.ToUnixTimeMilliseconds(),
            Labeler = value => model.Time(DateTimeOffset.FromUnixTimeMilliseconds((long)value), includeDay),
            LabelsPaint = new SolidColorPaint(foreground),
            TextSize = compact ? 10 : 12,
            UnitWidth = Math.Max(1, (range.End - range.Start).TotalMilliseconds / CollectorProtocol.MaximumPageSize),
            MinStep = compact ? TimeSpan.FromMinutes(5).TotalMilliseconds : TimeSpan.FromSeconds(5).TotalMilliseconds
        };
        Plot.XAxes = [_time];
        Plot.YAxes = [new Axis
        {
            Labeler = value => model.Number(value, unit),
            LabelsPaint = new SolidColorPaint(foreground),
            SeparatorsPaint = new SolidColorPaint(foreground.WithAlpha(48), 1),
            TextSize = compact ? 10 : 12,
            MinLimit = percentage ? 0 : null,
            MaxLimit = percentage ? 100 : null
        }];
        if (points.Length > 0 && !compact)
        {
            var count = points.Sum(point => (long)point.Count);
            Summary.Text = model.Format(isEnergy ? "EnergySummary" : "SeriesSummary",
                model.Number(isEnergy ? points.Sum(point => point.Mean)
                    : points.Sum(point => point.Mean * point.Count) / count, unit),
                model.Number(points.Min(point => point.Minimum), unit), model.Number(points.Max(point => point.Maximum), unit), count);
        }

        ISeries MakeSeries(HistoryPoint[] values, Func<HistoryPoint, double> selector, string name, SKColor color, ChartDisplay mode)
        {
            var rendered = new List<ObservablePoint?>();
            foreach (var point in values)
            {
                if (point.BreakBefore)
                    rendered.Add(null);
                rendered.Add(new(point.At.ToUnixTimeMilliseconds(), selector(point)));
            }

            return mode == ChartDisplay.Bars
                ? new ColumnSeries<ObservablePoint?>
                {
                    Name = name, Values = rendered, Fill = new SolidColorPaint(color), Stroke = null,
                    MaxBarWidth = 28, XToolTipLabelFormatter = point => model.Date(DateTimeOffset.FromUnixTimeMilliseconds((long)point.Coordinate.SecondaryValue)),
                    YToolTipLabelFormatter = point => model.Number(point.Coordinate.PrimaryValue, unit)
                }
                : new LineSeries<ObservablePoint?>
                {
                    Name = name, Values = rendered, Stroke = new SolidColorPaint(color, 2),
                    LineSmoothness = 0, GeometrySize = values.Length < 4 ? 6 : 0,
                    GeometryFill = new SolidColorPaint(color), GeometryStroke = null,
                    Fill = mode == ChartDisplay.Area ? new SolidColorPaint(color.WithAlpha(37)) : null,
                    XToolTipLabelFormatter = point => model.Date(DateTimeOffset.FromUnixTimeMilliseconds((long)point.Coordinate.SecondaryValue)),
                    YToolTipLabelFormatter = point => model.Number(point.Coordinate.PrimaryValue, unit)
                };
        }
    }

    private void PlotPointerWheelChanged(object sender, PointerRoutedEventArgs args)
    {
        var point = args.GetCurrentPoint(Plot);
        if (!point.Properties.IsHorizontalMouseWheel &&
            TryZoomWheel(args.KeyModifiers, point.Properties.MouseWheelDelta, point.Position.X))
            args.Handled = true;
    }

    internal bool TryZoomWheel(VirtualKeyModifiers modifiers, int delta, double pointerX)
    {
        if (_wheelRange is not { } range || (modifiers & VirtualKeyModifiers.Control) == 0 || delta == 0)
            return false;

        const double wheelDetent = 120;
        var chart = Plot.CoreChart;
        var width = chart.DrawMarginSize.Width;
        var anchor = width > 0 ? Math.Clamp((pointerX - chart.DrawMarginLocation.X) / width, 0, 1) : 0.5;
        AdjustWindow(range, Math.Pow(0.8, delta / wheelDetent), 0, anchor);
        return true;
    }

    internal void ResetZoom(HistoryWindow range)
    {
        if (_time is not null)
        {
            _time.MinLimit = range.Start.ToUnixTimeMilliseconds();
            _time.MaxLimit = range.End.ToUnixTimeMilliseconds();
        }
    }

    internal void AdjustWindow(HistoryWindow range, double zoom, double shift, double anchor = 0.5)
    {
        if (_time is null)
            return;
        var start = (double)range.Start.ToUnixTimeMilliseconds();
        var end = (double)range.End.ToUnixTimeMilliseconds();
        var minimum = _time.MinLimit ?? start;
        var maximum = _time.MaxLimit ?? end;
        var span = maximum - minimum;
        var updated = Math.Clamp(span * zoom, Math.Min(end - start, 1000), end - start);
        var left = Math.Clamp(minimum + (span - updated) * anchor + span * shift, start, end - updated);
        _time.MinLimit = left;
        _time.MaxLimit = left + updated;
    }
}
