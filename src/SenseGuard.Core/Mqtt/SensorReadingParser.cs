using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using SenseGuard.Core.Models;

namespace SenseGuard.Core.Mqtt;

/// <summary>
/// Converts SenseGuard MQTT messages into SensorReadings.
/// Shared by the Service and the Dashboard so both read messages exactly the same way.
/// </summary>
public static class SensorReadingParser
{
    /// <summary>
    /// Parses a topic like "senseguard/fridge1/temperature" with payload {"value": 4.5}.
    /// Returns false for anything malformed instead of throwing.
    /// </summary>
    public static bool TryParse(string topic, string payload, [NotNullWhen(true)] out SensorReading? reading)
    {
        reading = null;

        var parts = topic.Split('/');
        if (parts.Length != 3)
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(payload);

            // TryGetDouble throws (instead of returning false) when the value is not a number,
            // e.g. {"value":"hot"}, so the type is checked first.
            if (!document.RootElement.TryGetProperty("value", out var valueElement) ||
                valueElement.ValueKind != JsonValueKind.Number ||
                !valueElement.TryGetDouble(out var value))
            {
                return false;
            }

            reading = new SensorReading(parts[1], parts[2], value, DateTime.UtcNow);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}