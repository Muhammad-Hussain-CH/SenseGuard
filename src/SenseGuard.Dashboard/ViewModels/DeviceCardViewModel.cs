using System.Globalization;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using SenseGuard.Core.Models;

namespace SenseGuard.Dashboard.ViewModels;

/// <summary>
/// One device card: latest values, a sparkline of recent history, and status.
/// </summary>
public partial class DeviceCardViewModel : ObservableObject
{
    private const int SparklineCapacity = 40;
    private const double SparklineWidth = 240;
    private const double SparklineHeight = 36;

    private readonly Dictionary<string, double> _latestValues = new(StringComparer.OrdinalIgnoreCase);
    private readonly Queue<double> _history = new();

    private bool _isOffline;
    private bool _hasActiveIncident;

    public DeviceCardViewModel(string deviceKey)
    {
        DeviceKey = deviceKey;
        DisplayName = deviceKey;
        SensorsText = "";
        PrimaryValue = "--";
        SecondaryValue = "";
        LastSeenText = "Waiting for data";
        SparklinePoints = new PointCollection();
    }

    public string DeviceKey { get; }

    public DateTime LastSeenUtc { get; private set; }

    [ObservableProperty]
    public partial string DisplayName { get; set; }

    [ObservableProperty]
    public partial string SensorsText { get; set; }

    [ObservableProperty]
    public partial string PrimaryValue { get; set; }

    [ObservableProperty]
    public partial string SecondaryValue { get; set; }

    [ObservableProperty]
    public partial DeviceStatus Status { get; set; }

    [ObservableProperty]
    public partial string LastSeenText { get; set; }

    [ObservableProperty]
    public partial PointCollection SparklinePoints { get; set; }

    public void ApplyReading(SensorReading reading)
    {
        _latestValues[reading.SensorType] = reading.Value;
        LastSeenUtc = reading.TimestampUtc;

        // Temperature is the "hero" value when a device has it; otherwise the first sensor.
        var primaryType = _latestValues.ContainsKey("temperature") ? "temperature" : _latestValues.Keys.First();

        PrimaryValue = Format(primaryType, _latestValues[primaryType]);
        SecondaryValue = string.Join("   ", _latestValues
            .Where(kv => !kv.Key.Equals(primaryType, StringComparison.OrdinalIgnoreCase))
            .Select(kv => Format(kv.Key, kv.Value)));
        SensorsText = string.Join(" · ", _latestValues.Keys.Select(Capitalize));

        if (reading.SensorType.Equals(primaryType, StringComparison.OrdinalIgnoreCase))
        {
            AddToSparkline(reading.Value);
        }

        _isOffline = false;
        UpdateStatus();
    }

    /// <summary>Called by the Overview when the alert engine opens or closes an incident for this device.</summary>
    public void SetActiveIncident(bool hasActiveIncident)
    {
        _hasActiveIncident = hasActiveIncident;
        UpdateStatus();
    }

    public void RefreshStatus(DateTime nowUtc, TimeSpan offlineAfter)
    {
        var silentFor = nowUtc - LastSeenUtc;

        if (silentFor >= offlineAfter)
        {
            _isOffline = true;
            LastSeenText = $"No data for {FormatDuration(silentFor)} · last value shown";
        }
        else
        {
            LastSeenText = silentFor.TotalSeconds < 5
                ? "Updated just now"
                : $"Updated {silentFor.TotalSeconds:F0} s ago";
        }

        UpdateStatus();
    }

    // Offline wins over Critical: a frozen value must never look live.
    private void UpdateStatus() =>
        Status = _isOffline ? DeviceStatus.Offline
               : _hasActiveIncident ? DeviceStatus.Critical
               : DeviceStatus.Normal;

    private void AddToSparkline(double value)
    {
        _history.Enqueue(value);
        while (_history.Count > SparklineCapacity)
        {
            _history.Dequeue();
        }

        // Scale to the data, but never zoom in tighter than 1 unit,
        // so normal sensor noise looks calm instead of dramatic.
        var min = _history.Min();
        var max = _history.Max();
        var range = Math.Max(max - min, 1.0);
        var low = (min + max) / 2 - range / 2;

        var step = SparklineWidth / (SparklineCapacity - 1);
        var offset = SparklineCapacity - _history.Count; // newest point always at the right edge

        var points = new PointCollection();
        var index = 0;
        foreach (var v in _history)
        {
            var x = (offset + index) * step;
            var y = SparklineHeight - 2 - (v - low) / range * (SparklineHeight - 4);
            points.Add(new Point(x, y));
            index++;
        }

        points.Freeze(); // read-only after creation: faster to render
        SparklinePoints = points;
    }

    private static string Format(string sensorType, double value) => sensorType.ToLowerInvariant() switch
    {
        "temperature" => $"{value:F1}°C",
        "humidity" => $"{value:F0}%",
        _ => value.ToString("F1", CultureInfo.CurrentCulture)
    };

    private static string FormatDuration(TimeSpan duration) => duration.TotalSeconds switch
    {
        < 60 => $"{duration.TotalSeconds:F0} s",
        < 3600 => $"{duration.TotalMinutes:F0} min",
        _ => $"{duration.TotalHours:F0} h"
    };

    private static string Capitalize(string text) =>
        text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
}