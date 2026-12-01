namespace SenseGuard.Data.Entities;

/// <summary>
/// One stored measurement from a device.
/// </summary>
public class Reading
{
    public long Id { get; set; }

    public int DeviceId { get; set; }

    public Device Device { get; set; } = null!;

    public required string SensorType { get; set; }

    public double Value { get; set; }

    public DateTime TimestampUtc { get; set; }
}