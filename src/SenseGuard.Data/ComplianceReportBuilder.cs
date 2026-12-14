using Microsoft.EntityFrameworkCore;
using SenseGuard.Core.Models;

namespace SenseGuard.Data;

/// <summary>
/// Builds a compliance report from the database: for every active rule and every device it applies to,
/// the statistics of the period, how much of the time the value was in range, and the incidents.
/// The heavy work (min, max, average, counts) runs inside SQLite, so even millions of readings stay fast.
/// </summary>
public sealed class ComplianceReportBuilder(IDbContextFactory<SenseGuardDbContext> contextFactory)
{
    public async Task<ComplianceReport> BuildAsync(DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);

        var rules = await db.AlertRules.AsNoTracking()
            .Where(r => r.IsEnabled)
            .OrderBy(r => r.Name)
            .ToListAsync(cancellationToken);

        var devices = await db.Devices.AsNoTracking()
            .OrderBy(d => d.DeviceKey)
            .ToListAsync(cancellationToken);

        // Alerts from a little before the period too, so an incident that started earlier is measured correctly.
        var alerts = (await db.Alerts.AsNoTracking()
                .Where(a => a.TimestampUtc >= fromUtc.AddDays(-7) && a.TimestampUtc <= toUtc)
                .OrderBy(a => a.TimestampUtc)
                .Select(a => new { a.IncidentKey, a.Severity, a.TimestampUtc })
                .ToListAsync(cancellationToken))
            .Select(a => (a.IncidentKey, a.Severity, Time: DateTime.SpecifyKind(a.TimestampUtc, DateTimeKind.Utc)))
            .ToList();

        var rows = new List<ComplianceRow>();

        foreach (var rule in rules)
        {
            var unit = SensorUnits.For(rule.SensorType);

            foreach (var device in devices.Where(d => rule.DeviceId == "*" || rule.DeviceId.Equals(d.DeviceKey, StringComparison.OrdinalIgnoreCase)))
            {
                var readings = db.Readings.Where(r =>
                    r.DeviceId == device.Id &&
                    r.SensorType == rule.SensorType &&
                    r.TimestampUtc >= fromUtc &&
                    r.TimestampUtc < toUtc);

                var count = await readings.LongCountAsync(cancellationToken);

                if (count == 0)
                {
                    // A rule for "all devices" only concerns devices that have that sensor.
                    if (rule.DeviceId != "*")
                    {
                        rows.Add(new ComplianceRow(device.DeviceKey, device.Name, rule.Name, rule.SensorType,
                            rule.DescribeRange(unit), 0, null, null, null, null, 0, TimeSpan.Zero, TimeSpan.Zero,
                            ComplianceStatus.NoData));
                    }

                    continue;
                }

                var min = await readings.MinAsync(r => r.Value, cancellationToken);
                var max = await readings.MaxAsync(r => r.Value, cancellationToken);
                var average = await readings.AverageAsync(r => r.Value, cancellationToken);

                double? low = rule.Min;
                double? high = rule.Max;
                var inRange = await readings.LongCountAsync(
                    r => (low == null || r.Value >= low) && (high == null || r.Value <= high), cancellationToken);

                var (incidents, outOfRange, longest) = MeasureIncidents(
                    alerts.Where(a => a.IncidentKey == $"{rule.Name}|{device.DeviceKey}")
                          .Select(a => (a.Severity, a.Time)),
                    fromUtc, toUtc);

                rows.Add(new ComplianceRow(
                    device.DeviceKey, device.Name, rule.Name, rule.SensorType, rule.DescribeRange(unit),
                    count, min, average, max, 100.0 * inRange / count,
                    incidents, outOfRange, longest,
                    incidents == 0 ? ComplianceStatus.Compliant : ComplianceStatus.NeedsReview));
            }
        }

        var connectivity = devices
            .Select(d => new ConnectivityRow(
                d.DeviceKey,
                d.Name,
                alerts.Count(a => a.IncidentKey == Alert.OfflineIncidentPrefix + d.DeviceKey
                                  && a.Severity == AlertSeverity.Critical
                                  && a.Time >= fromUtc),
                d.LastSeenUtc is { } seen ? DateTime.SpecifyKind(seen, DateTimeKind.Utc) : null))
            .ToList();

        return new ComplianceReport(fromUtc, toUtc, DateTime.UtcNow, rows, connectivity);
    }

    /// <summary>
    /// Pairs each Critical alert with the alert that closed it, and measures how long the value
    /// stayed out of range inside the period. An incident still open at the end is measured up to the end.
    /// </summary>
    private static (int Incidents, TimeSpan Total, TimeSpan Longest) MeasureIncidents(
        IEnumerable<(AlertSeverity Severity, DateTime Time)> events, DateTime fromUtc, DateTime toUtc)
    {
        var incidents = 0;
        var total = TimeSpan.Zero;
        var longest = TimeSpan.Zero;
        DateTime? openedAt = null;

        void Close(DateTime closedAt)
        {
            // Only the part of the incident that falls inside the period counts.
            var start = openedAt!.Value < fromUtc ? fromUtc : openedAt.Value;
            var end = closedAt > toUtc ? toUtc : closedAt;
            if (end > start)
            {
                var duration = end - start;
                total += duration;
                if (duration > longest)
                {
                    longest = duration;
                }
            }

            openedAt = null;
        }

        foreach (var (severity, time) in events)
        {
            if (severity == AlertSeverity.Critical && openedAt is null)
            {
                openedAt = time;
                if (time >= fromUtc)
                {
                    incidents++;
                }
            }
            else if (severity == AlertSeverity.Info && openedAt is not null)
            {
                Close(time);
            }
        }

        if (openedAt is not null)
        {
            Close(toUtc);
        }

        return (incidents, total, longest);
    }
}
