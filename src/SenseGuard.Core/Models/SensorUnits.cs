namespace SenseGuard.Core.Models;

/// <summary>
/// Display units for each sensor type, shared by the Service and the Dashboard.
/// </summary>
public static class SensorUnits
{
    public static string For(string sensorType) => sensorType.ToLowerInvariant() switch
    {
        "temperature" => "°C",
        "humidity" => "%",
        _ => ""
    };
}
