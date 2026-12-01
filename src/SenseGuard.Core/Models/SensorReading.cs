namespace SenseGuard.Core.Models;

/// <summary>
/// A single measurement received from a SenseGuard device.
/// </summary>
public sealed record SensorReading(
    string DeviceId,
    string SensorType,
    double Value,
    DateTime TimestampUtc);