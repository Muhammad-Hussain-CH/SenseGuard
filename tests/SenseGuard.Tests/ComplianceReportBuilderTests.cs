using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SenseGuard.Core.Models;
using SenseGuard.Data;
using SenseGuard.Data.Entities;
using Xunit;

namespace SenseGuard.Tests;

/// <summary>
/// Runs the report builder against a real SQLite database kept in memory,
/// so the SQL that EF Core generates is tested too, not just the C#.
/// </summary>
public sealed class ComplianceReportBuilderTests : IDisposable
{
    private static readonly DateTime From = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime To = From.AddHours(1);

    private readonly InMemoryDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Calculates_statistics_time_in_range_and_incidents()
    {
        await using (var db = _database.CreateDbContext())
        {
            var fridge = new Device { DeviceKey = "fridge1", Name = "Vaccine fridge", CreatedUtc = From };
            db.Devices.Add(fridge);

            // 10 readings: 8 inside 2–8°C, 2 above it.
            double[] values = [4, 5, 5, 6, 4, 5, 9, 10, 5, 4];
            for (var i = 0; i < values.Length; i++)
            {
                db.Readings.Add(new Reading
                {
                    Device = fridge,
                    SensorType = "temperature",
                    Value = values[i],
                    TimestampUtc = From.AddMinutes(i * 5)
                });
            }

            db.AlertRules.Add(new ThresholdRule
            {
                Name = "Fridge temperature", DeviceId = "fridge1", SensorType = "temperature", Min = 2, Max = 8
            });

            // One incident that lasted 7 minutes.
            db.Alerts.Add(AlertRow("Fridge temperature|fridge1", AlertSeverity.Critical, From.AddMinutes(30)));
            db.Alerts.Add(AlertRow("Fridge temperature|fridge1", AlertSeverity.Info, From.AddMinutes(37)));

            await db.SaveChangesAsync();
        }

        var report = await new ComplianceReportBuilder(_database).BuildAsync(From, To);

        var row = Assert.Single(report.Rows);
        Assert.Equal(10, row.Readings);
        Assert.Equal(4, row.Min);
        Assert.Equal(10, row.Max);
        Assert.Equal(5.7, row.Average!.Value, precision: 2);
        Assert.Equal(80.0, row.InRangePercent!.Value, precision: 2);
        Assert.Equal(1, row.Incidents);
        Assert.Equal(TimeSpan.FromMinutes(7), row.LongestExcursion);
        Assert.Equal(ComplianceStatus.NeedsReview, row.Status);
        Assert.False(report.IsFullyCompliant);
    }

    [Fact]
    public async Task Device_without_incidents_is_compliant()
    {
        await using (var db = _database.CreateDbContext())
        {
            var fridge = new Device { DeviceKey = "fridge2", Name = "Insulin fridge", CreatedUtc = From };
            db.Devices.Add(fridge);
            db.Readings.Add(new Reading { Device = fridge, SensorType = "temperature", Value = 5, TimestampUtc = From.AddMinutes(1) });
            db.AlertRules.Add(new ThresholdRule { Name = "Insulin", DeviceId = "fridge2", SensorType = "temperature", Min = 2, Max = 8 });
            await db.SaveChangesAsync();
        }

        var report = await new ComplianceReportBuilder(_database).BuildAsync(From, To);

        Assert.Equal(ComplianceStatus.Compliant, Assert.Single(report.Rows).Status);
        Assert.True(report.IsFullyCompliant);
    }

    private static AlertRecord AlertRow(string incidentKey, AlertSeverity severity, DateTime time) => new()
    {
        DeviceKey = "fridge1",
        IncidentKey = incidentKey,
        Severity = severity,
        Title = "test",
        Message = "test",
        TimestampUtc = time
    };

    /// <summary>
    /// A SQLite database that lives only in memory, for the duration of one test.
    /// The connection must stay open: closing it deletes the database.
    /// </summary>
    private sealed class InMemoryDatabase : IDbContextFactory<SenseGuardDbContext>, IDisposable
    {
        private readonly SqliteConnection _connection = new("Data Source=:memory:");
        private readonly DbContextOptions<SenseGuardDbContext> _options;

        public InMemoryDatabase()
        {
            _connection.Open();
            _options = new DbContextOptionsBuilder<SenseGuardDbContext>().UseSqlite(_connection).Options;

            using var db = CreateDbContext();
            db.Database.EnsureCreated();
        }

        public SenseGuardDbContext CreateDbContext() => new(_options);

        public void Dispose() => _connection.Dispose();
    }
}
