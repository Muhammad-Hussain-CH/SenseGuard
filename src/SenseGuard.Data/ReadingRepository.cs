using Microsoft.EntityFrameworkCore;
using SenseGuard.Core.Interfaces;
using SenseGuard.Core.Models;
using SenseGuard.Data.Entities;

namespace SenseGuard.Data;

/// <summary>
/// Saves readings to the database. Unknown devices are registered automatically.
/// </summary>
public sealed class ReadingRepository(IDbContextFactory<SenseGuardDbContext> contextFactory)
    : IReadingRepository
{
    public async Task SaveAsync(SensorReading reading, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);

        var device = await db.Devices
            .FirstOrDefaultAsync(d => d.DeviceKey == reading.DeviceId, cancellationToken);

        if (device is null)
        {
            // First time we hear from this device: register it automatically.
            device = new Device
            {
                DeviceKey = reading.DeviceId,
                Name = reading.DeviceId,
                CreatedUtc = DateTime.UtcNow
            };
            db.Devices.Add(device);
        }

        device.LastSeenUtc = reading.TimestampUtc;

        db.Readings.Add(new Reading
        {
            Device = device,
            SensorType = reading.SensorType,
            Value = reading.Value,
            TimestampUtc = reading.TimestampUtc
        });

        await db.SaveChangesAsync(cancellationToken);
    }
}