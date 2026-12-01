using Microsoft.EntityFrameworkCore;
using SenseGuard.Data.Entities;

namespace SenseGuard.Data;

public sealed class SenseGuardDbContext(DbContextOptions<SenseGuardDbContext> options)
    : DbContext(options)
{
    public DbSet<Device> Devices => Set<Device>();
    public DbSet<Reading> Readings => Set<Reading>();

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
    }
}