using System.Threading.Channels;
using Microsoft.Extensions.Options;
using SenseGuard.Core.Models;

namespace SenseGuard.Service.Alerts;

/// <summary>
/// Checks every reading against the threshold rules and tracks device health.
/// Sends ONE alert when an incident starts and ONE message when it ends,
/// instead of repeating the alert for every reading.
/// </summary>
public sealed class AlertEngine
{
    private readonly AlertSettings _settings;
    private readonly ChannelWriter<Alert> _alertQueue;
    private readonly ILogger<AlertEngine> _logger;

    // Readings and offline checks arrive on different threads, so all state is guarded by this lock.
    private readonly Lock _lock = new();

    private readonly Dictionary<string, BreachState> _breaches = new();
    private readonly Dictionary<string, DateTime> _lastSeen = new();
    private readonly HashSet<string> _offlineDevices = new();

    public AlertEngine(IOptions<AlertSettings> settings, Channel<Alert> alertQueue, ILogger<AlertEngine> logger)
    {
        _settings = settings.Value;
        _alertQueue = alertQueue.Writer;
        _logger = logger;
    }

    public void ProcessReading(SensorReading reading)
    {
        lock (_lock)
        {
            _lastSeen[reading.DeviceId] = reading.TimestampUtc;

            if (_offlineDevices.Remove(reading.DeviceId))
            {
                Raise(new Alert(
                    reading.DeviceId,
                    Alert.OfflineIncidentPrefix + reading.DeviceId,
                    AlertSeverity.Info,
                    $"{reading.DeviceId} is back online",
                    $"{reading.DeviceId} is sending data again.",
                    reading.TimestampUtc));
            }

            foreach (var rule in _settings.Rules.Where(r => r.AppliesTo(reading)))
            {
                EvaluateRule(rule, reading);
            }
        }
    }

    public void CheckOfflineDevices(DateTime nowUtc)
    {
        lock (_lock)
        {
            foreach (var (deviceId, lastSeenUtc) in _lastSeen)
            {
                var silentFor = nowUtc - lastSeenUtc;

                // HashSet.Add returns false if the device is already marked offline,
                // so the offline alert is sent only once.
                if (silentFor.TotalSeconds >= _settings.OfflineAfterSeconds && _offlineDevices.Add(deviceId))
                {
                    Raise(new Alert(
                        deviceId,
                        Alert.OfflineIncidentPrefix + deviceId,
                        AlertSeverity.Critical,
                        $"{deviceId} is offline",
                        $"No data from {deviceId} for {silentFor.TotalSeconds:F0} seconds. Check its power and Wi-Fi.",
                        nowUtc));
                }
            }
        }
    }

    private void EvaluateRule(ThresholdRule rule, SensorReading reading)
    {
        // The incident key ties together the alert and its later "back to normal" message.
        var key = $"{rule.Name}|{reading.DeviceId}";
        var unit = UnitFor(reading.SensorType);
        _breaches.TryGetValue(key, out var state);

        if (rule.IsViolatedBy(reading.Value))
        {
            // Start timing the incident on the first bad reading.
            if (state is null)
            {
                state = new BreachState(reading.TimestampUtc);
                _breaches[key] = state;
            }

            var duration = reading.TimestampUtc - state.StartedUtc;

            if (!state.AlertSent && duration.TotalSeconds >= rule.DurationSeconds)
            {
                state.AlertSent = true;
                Raise(new Alert(
                    reading.DeviceId,
                    key,
                    AlertSeverity.Critical,
                    $"{rule.Name}: out of range",
                    $"{reading.DeviceId} {reading.SensorType} is {reading.Value:F1}{unit} " +
                    $"(allowed: {DescribeRange(rule, unit)}) for {duration.TotalSeconds:F0} seconds.",
                    reading.TimestampUtc));
            }
        }
        else if (state is not null)
        {
            // Value is back in range: the incident is over.
            _breaches.Remove(key);

            if (state.AlertSent)
            {
                Raise(new Alert(
                    reading.DeviceId,
                    key,
                    AlertSeverity.Info,
                    $"{rule.Name}: back to normal",
                    $"{reading.DeviceId} {reading.SensorType} is {reading.Value:F1}{unit} again " +
                    $"(allowed: {DescribeRange(rule, unit)}).",
                    reading.TimestampUtc));
            }
        }
    }

    private void Raise(Alert alert)
    {
        _logger.LogWarning("ALERT [{Severity}] {Title} - {Message}", alert.Severity, alert.Title, alert.Message);
        _alertQueue.TryWrite(alert);
    }

    private static string UnitFor(string sensorType) => sensorType.ToLowerInvariant() switch
    {
        "temperature" => "°C",
        "humidity" => "%",
        _ => ""
    };

    private static string DescribeRange(ThresholdRule rule, string unit) => (rule.Min, rule.Max) switch
    {
        (double min, double max) => $"{min:F1} to {max:F1}{unit}",
        (double min, null) => $"at least {min:F1}{unit}",
        (null, double max) => $"at most {max:F1}{unit}",
        _ => "any value"
    };

    private sealed class BreachState(DateTime startedUtc)
    {
        public DateTime StartedUtc { get; } = startedUtc;
        public bool AlertSent { get; set; }
    }
}