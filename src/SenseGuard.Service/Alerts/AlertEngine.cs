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
    private readonly RuleStore _rules;
    private readonly ChannelWriter<Alert> _alertQueue;
    private readonly ILogger<AlertEngine> _logger;

    // Readings and offline checks arrive on different threads, so all state is guarded by this lock.
    private readonly Lock _lock = new();

    private readonly Dictionary<string, BreachState> _breaches = new();
    private readonly Dictionary<string, DateTime> _lastSeen = new();
    private readonly HashSet<string> _offlineDevices = new();

    public AlertEngine(
        IOptions<AlertSettings> settings,
        RuleStore rules,
        Channel<Alert> alertQueue,
        ILogger<AlertEngine> logger)
    {
        _settings = settings.Value;
        _rules = rules;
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

            foreach (var rule in _rules.Current.Where(r => r.AppliesTo(reading)))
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

    /// <summary>
    /// Called once at startup. The engine's memory is lost when the Service restarts,
    /// so we reload incidents that were still open, letting the engine close them properly later.
    /// </summary>
    public void RestoreOpenIncidents(IEnumerable<Alert> openIncidents)
    {
        lock (_lock)
        {
            foreach (var incident in openIncidents)
            {
                if (incident.IsOfflineIncident)
                {
                    // The next reading from this device will raise "back online".
                    _offlineDevices.Add(incident.DeviceId);
                    continue;
                }

                // The incident key is "{rule name}|{device}". If that rule still exists,
                // remember the incident as already alerted, so the next normal reading closes it.
                var ruleName = incident.IncidentKey.Split('|')[0];
                if (_rules.Current.Any(r => r.Name == ruleName && r.IsEnabled))
                {
                    _breaches[incident.IncidentKey] = new BreachState(incident.TimestampUtc) { AlertSent = true };
                }
                else
                {
                    RaiseClosed(incident.DeviceId, incident.IncidentKey, ruleName);
                }
            }

            _logger.LogInformation("Restored open incidents from the database.");
        }
    }

    /// <summary>
    /// Called after the rules were edited. Incidents whose rule was deleted, renamed or disabled
    /// can never be closed by a reading anymore, so they are closed here.
    /// Rules that only changed their limits need nothing: the next reading is checked against the new limits.
    /// </summary>
    public void ReconcileWithRules()
    {
        lock (_lock)
        {
            foreach (var key in _breaches.Keys.ToList())
            {
                var ruleName = key.Split('|')[0];
                if (_rules.Current.Any(r => r.Name == ruleName && r.IsEnabled))
                {
                    continue;
                }

                var state = _breaches[key];
                _breaches.Remove(key);

                if (state.AlertSent)
                {
                    RaiseClosed(key[(ruleName.Length + 1)..], key, ruleName);
                }
            }
        }
    }

    private void EvaluateRule(ThresholdRule rule, SensorReading reading)
    {
        // The incident key ties together the alert and its later "back to normal" message.
        var key = $"{rule.Name}|{reading.DeviceId}";
        var unit = SensorUnits.For(reading.SensorType);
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
                    $"(allowed: {rule.DescribeRange(unit)}) for {duration.TotalSeconds:F0} seconds.",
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
                    $"(allowed: {rule.DescribeRange(unit)}).",
                    reading.TimestampUtc));
            }
        }
    }

    private void RaiseClosed(string deviceId, string incidentKey, string ruleName) =>
        Raise(new Alert(
            deviceId,
            incidentKey,
            AlertSeverity.Info,
            $"{ruleName}: closed",
            "This incident was closed because its rule was removed, renamed or disabled.",
            DateTime.UtcNow));

    private void Raise(Alert alert)
    {
        _logger.LogWarning("ALERT [{Severity}] {Title} - {Message}", alert.Severity, alert.Title, alert.Message);
        _alertQueue.TryWrite(alert);
    }

    private sealed class BreachState(DateTime startedUtc)
    {
        public DateTime StartedUtc { get; } = startedUtc;
        public bool AlertSent { get; set; }
    }
}
