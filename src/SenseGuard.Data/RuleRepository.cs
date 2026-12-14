using Microsoft.EntityFrameworkCore;
using SenseGuard.Core.Models;

namespace SenseGuard.Data;

/// <summary>
/// Reads, seeds and saves the alert rules stored in the database.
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

    /// <summary>
    /// Makes the stored rules exactly match the given list: updates existing rules,
    /// adds new ones (Id = 0) and deletes the ones that are missing.
    /// Runs in a transaction, so a failure never leaves a half-saved set of rules.
    /// </summary>
    public async Task ReplaceAllAsync(IReadOnlyList<ThresholdRule> rules, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var existing = await db.AlertRules.ToListAsync(cancellationToken);
        var keptIds = rules.Where(r => r.Id != 0).Select(r => r.Id).ToHashSet();

        db.AlertRules.RemoveRange(existing.Where(r => !keptIds.Contains(r.Id)));

        foreach (var rule in rules)
        {
            var target = rule.Id == 0 ? null : existing.FirstOrDefault(r => r.Id == rule.Id);

            if (target is null)
            {
                target = new ThresholdRule();
                db.AlertRules.Add(target);
            }

            target.Name = rule.Name;
            target.DeviceId = rule.DeviceId;
            target.SensorType = rule.SensorType;
            target.Min = rule.Min;
            target.Max = rule.Max;
            target.DurationSeconds = rule.DurationSeconds;
            target.IsEnabled = rule.IsEnabled;
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
