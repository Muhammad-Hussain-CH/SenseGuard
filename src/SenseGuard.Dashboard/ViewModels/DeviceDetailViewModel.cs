using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using SenseGuard.Core.Models;
using SenseGuard.Dashboard.Services;
using SenseGuard.Data;
using SkiaSharp;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Navigation;

namespace SenseGuard.Dashboard.ViewModels;

/// <summary>One choice in the time-range selector.</summary>
public sealed record TimeRangeOption(string Label, TimeSpan Span);

/// <summary>
/// The detail page for one device: chart, statistics and incident timeline.
/// Disposed when the user leaves the page, so it stops listening to live data.
/// </summary>
public sealed partial class DeviceDetailViewModel : ObservableObject, IDisposable
{
    private const int TimelineSize = 10;
    private const int MaxChartPoints = 400;

    private readonly ReadingHistoryReader _readings;
    private readonly AlertHistoryReader _alerts;
    private readonly RuleRepository _rules;
    private readonly LiveDataService _liveData;
    private readonly NavigationService _navigation;
    private readonly ThemeService _theme;

    // Chart building blocks. They live for the whole page; only their data and colors change.
    private readonly LineSeries<DateTimePoint> _lineSeries;
    private readonly Axis _xAxis;
    private readonly Axis _yAxis;
    private ObservableCollection<DateTimePoint> _chartValues = new();
    private SKColor _safeZoneColor;

    private IReadOnlyList<ThresholdRule> _allRules = [];
    private ThresholdRule? _currentRule;
    private CancellationTokenSource? _loadCancellation;
    private bool _isInitialized;

    public DeviceDetailViewModel(
        string deviceKey,
        ReadingHistoryReader readings,
        AlertHistoryReader alerts,
        RuleRepository rules,
        LiveDataService liveData,
        NavigationService navigation,
        ThemeService theme)
    {
        _readings = readings;
        _alerts = alerts;
        _rules = rules;
        _liveData = liveData;
        _navigation = navigation;
        _theme = theme;

        DeviceKey = deviceKey;
        RangeOptions =
        [
            new("1 hour", TimeSpan.FromHours(1)),
            new("24 hours", TimeSpan.FromHours(24)),
            new("7 days", TimeSpan.FromDays(7)),
        ];
        SelectedRange = RangeOptions[0];

        CurrentValueText = "--";
        SafeRangeText = "";
        MinText = "--";
        AvgText = "--";
        MaxText = "--";
        InRangeText = "--";
        ChartMessage = "Loading readings…";

        // The chart: one line, a time axis, a value axis, and (later) the shaded safe zone.
        _lineSeries = new LineSeries<DateTimePoint>
        {
            Values = _chartValues,
            GeometrySize = 0,      // no dots on every point: a clean line
            LineSmoothness = 0.2,  // slightly rounded, still honest to the data
            Fill = null            // no area fill (it would look wrong for negative values like -18°C)
        };
        _xAxis = new Axis { Labeler = FormatTimeLabel, TextSize = 12 };
        _yAxis = new Axis { Labeler = value => value.ToString("F1"), TextSize = 12 };

        Series = [_lineSeries];
        XAxes = [_xAxis];
        YAxes = [_yAxis];
        Sections = [];

        ApplyThemeColors(theme.IsDark);
        _theme.ThemeChanged += ApplyThemeColors;
        _liveData.ReadingReceived += OnLiveReading;

        _ = InitializeAsync();
    }

    public string DeviceKey { get; }

    public ObservableCollection<string> SensorOptions { get; } = new();

    public IReadOnlyList<TimeRangeOption> RangeOptions { get; }

    public ObservableCollection<AlertItemViewModel> Timeline { get; } = new();

    public ISeries[] Series { get; }

    public Axis[] XAxes { get; }

    public Axis[] YAxes { get; }

    /// <summary>The shaded safe zone behind the line (empty when the sensor has no rule).</summary>
    [ObservableProperty]
    public partial RectangularSection[] Sections { get; set; }

    [ObservableProperty]
    public partial string? SelectedSensor { get; set; }

    [ObservableProperty]
    public partial TimeRangeOption SelectedRange { get; set; }

    [ObservableProperty]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    public partial string CurrentValueText { get; set; }

    [ObservableProperty]
    public partial string SafeRangeText { get; set; }

    [ObservableProperty]
    public partial string MinText { get; set; }

    [ObservableProperty]
    public partial string AvgText { get; set; }

    [ObservableProperty]
    public partial string MaxText { get; set; }

    [ObservableProperty]
    public partial string InRangeText { get; set; }

    /// <summary>Shown over the chart while loading or when there is no data; empty otherwise.</summary>
    [ObservableProperty]
    public partial string ChartMessage { get; set; }

    // Changing the sensor or time range reloads the data.
    partial void OnSelectedSensorChanged(string? value)
    {
        if (_isInitialized)
        {
            _ = LoadAsync();
        }
    }

    partial void OnSelectedRangeChanged(TimeRangeOption value)
    {
        if (_isInitialized)
        {
            _ = LoadAsync();
        }
    }

    [RelayCommand]
    private void GoBack() => _navigation.GoBack();

    private async Task InitializeAsync()
    {
        try
        {
            _allRules = await _rules.GetAllAsync();

            foreach (var sensor in await _readings.GetSensorTypesAsync(DeviceKey))
            {
                SensorOptions.Add(sensor);
            }

            foreach (var alert in await _alerts.GetForDeviceAsync(DeviceKey, TimelineSize))
            {
                Timeline.Add(new AlertItemViewModel(alert));
            }
        }
        catch (Exception)
        {
            ChartMessage = "Could not read the database. Is the Service running?";
            return;
        }

        // Pick temperature by default when the device has it. Set before _isInitialized,
        // so this first selection doesn't trigger a second, duplicate load.
        SelectedSensor = SensorOptions.FirstOrDefault(s => s.Equals("temperature", StringComparison.OrdinalIgnoreCase))
                         ?? SensorOptions.FirstOrDefault();

        _isInitialized = true;
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (SelectedSensor is not { } sensor)
        {
            ChartMessage = "This device has no stored readings yet.";
            return;
        }

        // If the user switches range quickly, cancel the older load so its results never overwrite newer ones.
        _loadCancellation?.Cancel();
        var cancellation = new CancellationTokenSource();
        _loadCancellation = cancellation;

        IsLoading = true;
        ChartMessage = "Loading readings…";

        try
        {
            var points = await _readings.GetReadingsAsync(
                DeviceKey, sensor, DateTime.UtcNow - SelectedRange.Span, cancellation.Token);

            var rule = FindRule(sensor);
            var unit = SensorUnits.For(sensor);

            SafeRangeText = rule is null
                ? "No alert rule for this sensor"
                : $"Safe range {rule.DescribeRange(unit)} · alert after {rule.DurationSeconds} s out of range";

            // Statistics use ALL raw readings, so the numbers are exact...
            UpdateStatistics(points, rule, unit);

            // ...while the chart uses a reduced set, so it stays fast even with 300,000 readings.
            _chartValues = new ObservableCollection<DateTimePoint>(
                Downsample(points, MaxChartPoints)
                    .Select(p => new DateTimePoint(p.TimestampUtc.ToLocalTime(), p.Value)));
            _lineSeries.Values = _chartValues;
            _lineSeries.Name = sensor;

            _currentRule = rule;
            UpdateSafeZone();

            if (points.Count > 0 && CurrentValueText == "--")
            {
                CurrentValueText = $"{points[^1].Value:F1}{unit}";
            }

            ChartMessage = points.Count == 0 ? "No readings in this period." : "";
        }
        catch (OperationCanceledException)
        {
            // A newer load replaced this one; nothing to do.
        }
        catch (Exception)
        {
            ChartMessage = "Could not read the history. Is the Service running?";
        }
        finally
        {
            if (_loadCancellation == cancellation)
            {
                IsLoading = false;
            }
        }
    }

    /// <summary>
    /// Reduces many points to at most maxPoints by averaging equal-sized groups.
    /// A screen is only ~1,000 pixels wide, so drawing 300,000 points would add nothing but lag.
    /// </summary>
    private static IReadOnlyList<ReadingPoint> Downsample(IReadOnlyList<ReadingPoint> points, int maxPoints)
    {
        if (points.Count <= maxPoints)
        {
            return points;
        }

        var groupSize = (int)Math.Ceiling(points.Count / (double)maxPoints);

        return points
            .Chunk(groupSize)
            .Select(group => new ReadingPoint(group[group.Length / 2].TimestampUtc, group.Average(p => p.Value)))
            .ToList();
    }

    private void UpdateStatistics(IReadOnlyList<ReadingPoint> points, ThresholdRule? rule, string unit)
    {
        if (points.Count == 0)
        {
            MinText = AvgText = MaxText = InRangeText = "--";
            return;
        }

        MinText = $"{points.Min(p => p.Value):F1}{unit}";
        AvgText = $"{points.Average(p => p.Value):F1}{unit}";
        MaxText = $"{points.Max(p => p.Value):F1}{unit}";

        // Readings arrive at a steady rate, so "share of readings in range" equals "share of time in range".
        InRangeText = rule is null
            ? "No rule"
            : $"{100.0 * points.Count(p => rule.IsWithinRange(p.Value)) / points.Count:F1}%";
    }

    private void UpdateSafeZone()
    {
        // Yi/Yj are the bottom and top of the shaded band. A missing limit (null) extends to the chart's edge.
        Sections = _currentRule is null
            ? []
            : [new RectangularSection { Yi = _currentRule.Min, Yj = _currentRule.Max, Fill = new SolidColorPaint(_safeZoneColor) }];
    }

    /// <summary>
    /// The chart draws with SkiaSharp, not WPF, so it can't use our XAML brushes.
    /// We give it matching colors here, and again whenever the theme changes.
    /// </summary>
    private void ApplyThemeColors(bool isDark)
    {
        var labelColor = SKColor.Parse(isDark ? "#8B949E" : "#59636E");
        var gridColor = SKColor.Parse(isDark ? "#262D38" : "#DDE1E6");
        var lineColor = SKColor.Parse(isDark ? "#2DD4BF" : "#0D9488");
        _safeZoneColor = SKColor.Parse(isDark ? "#1F3FB950" : "#1F1A7F37");

        _lineSeries.Stroke = new SolidColorPaint(lineColor, 2);

        foreach (var axis in new[] { _xAxis, _yAxis })
        {
            axis.LabelsPaint = new SolidColorPaint(labelColor);
            axis.SeparatorsPaint = new SolidColorPaint(gridColor, 1);
        }

        UpdateSafeZone();
    }

    // The chart stores time as "ticks" (a number); this turns it back into readable labels.
    private string FormatTimeLabel(double ticks)
    {
        if (ticks < DateTime.MinValue.Ticks || ticks > DateTime.MaxValue.Ticks)
        {
            return "";
        }

        var time = new DateTime((long)ticks);
        return SelectedRange.Span > TimeSpan.FromDays(1)
            ? time.ToString("d MMM")
            : time.ToString("HH:mm");
    }

    // A rule for this specific device wins over a "*" rule for all devices.
    private ThresholdRule? FindRule(string sensor) =>
        _allRules
            .Where(r => r.AppliesTo(DeviceKey, sensor))
            .OrderBy(r => r.DeviceId == "*")
            .FirstOrDefault();

    private void OnLiveReading(SensorReading reading)
    {
        if (!reading.DeviceId.Equals(DeviceKey, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        Application.Current?.Dispatcher.InvokeAsync(() =>
        {
            if (!string.Equals(reading.SensorType, SelectedSensor, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            CurrentValueText = $"{reading.Value:F1}{SensorUnits.For(reading.SensorType)}";

            // Extend the chart live, and drop points that have slid out of the selected time range.
            if (_isInitialized && !IsLoading)
            {
                _chartValues.Add(new DateTimePoint(reading.TimestampUtc.ToLocalTime(), reading.Value));

                var cutoff = DateTime.Now - SelectedRange.Span;
                while (_chartValues.Count > 0 && _chartValues[0].DateTime < cutoff)
                {
                    _chartValues.RemoveAt(0);
                }

                ChartMessage = "";
            }
        });
    }

    public void Dispose()
    {
        // Stop listening, otherwise a closed page would keep receiving (and leaking) live data.
        _liveData.ReadingReceived -= OnLiveReading;
        _theme.ThemeChanged -= ApplyThemeColors;
        _loadCancellation?.Cancel();
    }
}