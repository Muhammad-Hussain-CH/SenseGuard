using Microsoft.EntityFrameworkCore;
using SenseGuard.Core.Interfaces;
using SenseGuard.Core.Models;
using SenseGuard.Data.Entities;

namespace SenseGuard.Data;

/// <summary>
/// An alert channel that "delivers" alerts into the database, building a permanent history.
/// </summary>
public sealed class DatabaseAlertChannel(IDbContextFactory<SenseGuardDbContext> contextFactory) : IAlertChannel
{
    public string Name => "database";

    public async Task SendAsync(Alert alert, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);

        db.Alerts.Add(new AlertRecord
        {
            DeviceKey = alert.DeviceId,
            IncidentKey = alert.IncidentKey,
            Severity = alert.Severity,
            Title = alert.Title,
            Message = alert.Message,
            TimestampUtc = alert.TimestampUtc
        });

        await db.SaveChangesAsync(cancellationToken);
    }
}