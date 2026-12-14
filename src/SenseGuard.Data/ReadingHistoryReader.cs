using Microsoft.EntityFrameworkCore;

namespace SenseGuard.Data;

/// <summary>One stored value at one moment in time.</summary>
public sealed record ReadingPoint(DateTime TimestampUtc, double Value);

/// <summary>
/// Reads historical readings for the device detail page.
/// </summary>
public sealed class ReadingHistoryReader(IDbContextFactory<SenseGuardDbContext> contextFactory)
{
    /// <summary>The sensor types this device has ever reported, e.g. temperature and humidity.</summary>
    public async Task<IReadOnlyList<string>> GetSensorTypesAsync(string deviceKey, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);

        var deviceId = await FindDeviceIdAsync(db, deviceKey, cancellationToken);
        if (deviceId is null)
        {
            return [];
        }

        return await db.Readings
            .Where(r => r.DeviceId == deviceId)
            .Select(r => r.SensorType)
            .Distinct()
            .OrderBy(sensorType => sensorType)
            .ToListAsync(cancellationToken);
    }

    /// <summary>All readings of one sensor since the given moment, oldest first.</summary>
    public async Task<IReadOnlyList<ReadingPoint>> GetReadingsAsync(
        string deviceKey, string sensorType, DateTime fromUtc, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);

        var deviceId = await FindDeviceIdAsync(db, deviceKey, cancellationToken);
        if (deviceId is null)
        {
            return [];
        }

        // Filtering by DeviceId + SensorType + TimestampUtc uses our composite index directly.
        var rows = await db.Readings
            .AsNoTracking()
            .Where(r => r.DeviceId == deviceId && r.SensorType == sensorType && r.TimestampUtc >= fromUtc)
            .OrderBy(r => r.TimestampUtc)
            .Select(r => new { r.TimestampUtc, r.Value })
            .ToListAsync(cancellationToken);

        // SQLite forgets that the stored times were UTC, so we restore that explicitly.
        return rows
            .Select(r => new ReadingPoint(DateTime.SpecifyKind(r.TimestampUtc, DateTimeKind.Utc), r.Value))
            .ToList();
    }

    private static Task<int?> FindDeviceIdAsync(SenseGuardDbContext db, string deviceKey, CancellationToken cancellationToken) =>
        db.Devices
            .Where(d => d.DeviceKey == deviceKey)
            .Select(d => (int?)d.Id)
            .FirstOrDefaultAsync(cancellationToken);
}
