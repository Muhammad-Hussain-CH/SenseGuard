namespace SenseGuard.Core.Models;

/// <summary>
/// "Alert if [sensor] on [device] is outside [Min..Max] for at least [DurationSeconds]."
/// Stored in the database (AlertRules table). appsettings.json only provides the first defaults.
/// </summary>
public class ThresholdRule
{
    public int Id { get; set; }

    public string Name { get; set; } = "";

    /// <summary>A specific device key, or "*" for all devices.</summary>
    public string DeviceId { get; set; } = "*";

    public string SensorType { get; set; } = "";

    public double? Min { get; set; }

    public double? Max { get; set; }

    public int DurationSeconds { get; set; } = 300;

    public bool IsEnabled { get; set; } = true;

    public bool AppliesTo(SensorReading reading) =>
        IsEnabled && AppliesTo(reading.DeviceId, reading.SensorType);

    public bool AppliesTo(string deviceId, string sensorType) =>
        (DeviceId == "*" || DeviceId.Equals(deviceId, StringComparison.OrdinalIgnoreCase)) &&
        SensorType.Equals(sensorType, StringComparison.OrdinalIgnoreCase);

    public bool IsViolatedBy(double value) =>
        (Min is not null && value < Min) || (Max is not null && value > Max);

    public bool IsWithinRange(double value) => !IsViolatedBy(value);

    /// <summary>Human-readable range, e.g. "2.0 to 8.0°C" or "at most 30.0°C".</summary>
    public string DescribeRange(string unit) => (Min, Max) switch
    {
        (double min, double max) => $"{min:F1} to {max:F1}{unit}",
        (double min, null) => $"at least {min:F1}{unit}",
        (null, double max) => $"at most {max:F1}{unit}",
        _ => "any value"
    };
}
