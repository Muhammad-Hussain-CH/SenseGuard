namespace SenseGuard.Simulator;

/// <summary>
/// A simulated ESP32 device with one or more sensors.
/// </summary>
public sealed class SimulatedDevice(
    string deviceKey,
    string description,
    params SimulatedSensor[] sensors)
{
    public string DeviceKey { get; } = deviceKey;
    public string Description { get; } = description;
    public IReadOnlyList<SimulatedSensor> Sensors { get; } = sensors;

    /// <summary>When true, readings drift toward dangerous values.</summary>
    public bool IsFailing { get; set; }

    /// <summary>When true, the device stops sending (power cut, Wi-Fi down).</summary>
    public bool IsOffline { get; set; }

    public string Status => IsOffline ? "OFFLINE" : IsFailing ? "FAILING" : "Normal";
}