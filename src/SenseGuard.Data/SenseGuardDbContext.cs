using Microsoft.EntityFrameworkCore;
using SenseGuard.Core.Models;
using SenseGuard.Data.Entities;

namespace SenseGuard.Data;

public sealed class SenseGuardDbContext(DbContextOptions<SenseGuardDbContext> options)
    : DbContext(options)
{
    public DbSet<Device> Devices => Set<Device>();
    public DbSet<Reading> Readings => Set<Reading>();
    public DbSet<AlertRecord> Alerts => Set<AlertRecord>();
    public DbSet<ThresholdRule> AlertRules => Set<ThresholdRule>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Device>(entity =>
        {
            // Two devices can never share the same MQTT key.
            entity.HasIndex(d => d.DeviceKey).IsUnique();
            entity.Property(d => d.DeviceKey).HasMaxLength(64);
            entity.Property(d => d.Name).HasMaxLength(100);
            entity.Property(d => d.Location).HasMaxLength(200);
        });

        modelBuilder.Entity<Reading>(entity =>
        {
            entity.Property(r => r.SensorType).HasMaxLength(32);

            // Speeds up the most common query: "readings for device X, sensor Y, in a time range".
            entity.HasIndex(r => new { r.DeviceId, r.SensorType, r.TimestampUtc });

            entity.HasOne(r => r.Device)
                  .WithMany(d => d.Readings)
                  .HasForeignKey(r => r.DeviceId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AlertRecord>(entity =>
        {
            entity.Property(a => a.DeviceKey).HasMaxLength(64);
            entity.Property(a => a.IncidentKey).HasMaxLength(200);
            entity.Property(a => a.Title).HasMaxLength(200);
            entity.Property(a => a.Message).HasMaxLength(500);

            // "Latest alerts" and "alerts in a time range" both sort by time.
            entity.HasIndex(a => a.TimestampUtc);
            entity.HasIndex(a => a.IncidentKey);
        });

        modelBuilder.Entity<ThresholdRule>(entity =>
        {
            entity.ToTable("AlertRules");
            entity.Property(r => r.Name).HasMaxLength(100);
            entity.Property(r => r.DeviceId).HasMaxLength(64);
            entity.Property(r => r.SensorType).HasMaxLength(32);
        });
    }
}
