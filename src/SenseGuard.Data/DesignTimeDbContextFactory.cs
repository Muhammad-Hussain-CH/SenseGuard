using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace SenseGuard.Data;

/// <summary>
/// Used only by the "dotnet ef" tool to create migrations.
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<SenseGuardDbContext>
{
    public SenseGuardDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<SenseGuardDbContext>()
            .UseSqlite($"Data Source={DatabasePaths.DefaultDatabasePath}")
            .Options;

        return new SenseGuardDbContext(options);
    }
}