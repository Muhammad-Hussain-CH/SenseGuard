using Microsoft.EntityFrameworkCore;
using SenseGuard.Core.Models;
using SenseGuard.Data.Entities;

namespace SenseGuard.Data;

/// <summary>
/// Reads alert history for the dashboard.
/// </summary>
public sealed class AlertHistoryReader(IDbContextFactory<SenseGuardDbContext> contextFactory)
{
    public async Task<IReadOnlyList<Alert>> GetRecentAsync(int count, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);

        var records = await db.Alerts
            .AsNoTracking()
            .OrderByDescending(a => a.TimestampUtc)
            .Take(count)
            .ToListAsync(cancellationToken);

        return records.Select(ToAlert).ToList();
    }

    /// <summary>The latest alerts of one device, newest first.</summary>
    public async Task<IReadOnlyList<Alert>> GetForDeviceAsync(string deviceKey, int count, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);

        var records = await db.Alerts
            .AsNoTracking()
            .Where(a => a.DeviceKey == deviceKey)
            .OrderByDescending(a => a.TimestampUtc)
            .Take(count)
            .ToListAsync(cancellationToken);

        return records.Select(ToAlert).ToList();
    }

    /// <summary>
    /// Incidents that are still open: the latest alert of each incident is Critical.
    /// </summary>
    public async Task<IReadOnlyList<Alert>> GetActiveIncidentsAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var since = DateTime.UtcNow.AddDays(-7);

        var records = await db.Alerts
            .AsNoTracking()
            .Where(a => a.TimestampUtc >= since)
            .OrderBy(a => a.TimestampUtc)
            .ToListAsync(cancellationToken);

        return records
            .GroupBy(a => a.IncidentKey)
            .Select(incident => incident.Last())
            .Where(latest => latest.Severity == AlertSeverity.Critical)
            .Select(ToAlert)
            .ToList();
    }

    // SQLite doesn't remember that a DateTime was UTC, so we restore that explicitly.
    private static Alert ToAlert(AlertRecord record) => new(
        record.DeviceKey,
        record.IncidentKey,
        record.Severity,
        record.Title,
        record.Message,
        DateTime.SpecifyKind(record.TimestampUtc, DateTimeKind.Utc));
}
