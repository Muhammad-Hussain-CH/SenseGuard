using SenseGuard.Core.Models;

namespace SenseGuard.Service.Alerts;

/// <summary>
/// Alert configuration, loaded from the "Alerts" section of appsettings.json.
/// </summary>
public sealed class AlertSettings
{
    /// <summary>A device is considered offline after this many seconds of silence.</summary>
    public int OfflineAfterSeconds { get; set; } = 120;

    public List<ThresholdRule> Rules { get; set; } = new();
}

/// <summary>
/// "Alert if [sensor] on [device] is outside [Min..Max] for at least [DurationSeconds]."
/// </summary>
public sealed class ThresholdRule
{
    public string Name { get; set; } = "";

    /// <summary>A specific device key, or "*" for all devices.</summary>
    public string DeviceId { get; set; } = "*";

    public string SensorType { get; set; } = "";

    public double? Min { get; set; }

    public double? Max { get; set; }

    public int DurationSeconds { get; set; } = 300;

    public bool AppliesTo(SensorReading reading) =>
        (DeviceId == "*" || DeviceId.Equals(reading.DeviceId, StringComparison.OrdinalIgnoreCase)) &&
        SensorType.Equals(reading.SensorType, StringComparison.OrdinalIgnoreCase);

    public bool IsViolatedBy(double value) =>
        (Min is not null && value < Min) || (Max is not null && value > Max);
}