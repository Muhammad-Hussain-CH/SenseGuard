namespace SenseGuard.Data.Entities;

/// <summary>
/// A physical SenseGuard device (one ESP32), e.g. a fridge or server room monitor.
/// </summary>
public class Device
{
    public int Id { get; set; }

    /// <summary>The ID used in MQTT topics, e.g. "fridge1".</summary>
    public required string DeviceKey { get; set; }

    /// <summary>Friendly name shown in the dashboard, e.g. "Vaccine Fridge 1".</summary>
    public required string Name { get; set; }

    public string? Location { get; set; }

    public DateTime CreatedUtc { get; set; }

    public DateTime? LastSeenUtc { get; set; }

    public List<Reading> Readings { get; set; } = [];
}