using Microsoft.EntityFrameworkCore;
using SenseGuard.Core.Models;

namespace SenseGuard.Data;

/// <summary>
/// Reads and seeds the alert rules stored in the database.
/// </summary>
public sealed class RuleRepository(IDbContextFactory<SenseGuardDbContext> contextFactory)
{
    public async Task<IReadOnlyList<ThresholdRule>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);

        return await db.AlertRules
            .AsNoTracking()
            .OrderBy(r => r.Name)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Copies the default rules into the database, but only if it has no rules yet.
    /// After the first start, the database is the source of truth.
    /// </summary>
    public async Task SeedIfEmptyAsync(IEnumerable<ThresholdRule> defaults, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);

        if (await db.AlertRules.AnyAsync(cancellationToken))
        {
            return;
        }

        foreach (var rule in defaults)
        {
            rule.Id = 0; // let the database assign the key
            db.AlertRules.Add(rule);
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
