using SenseGuard.Core.Models;

namespace SenseGuard.Service.Alerts;

/// <summary>
/// Holds the active alert rules in memory, loaded from the database at startup.
/// The whole list is swapped in one step, so a reader never sees a half-updated set.
/// </summary>
public sealed class RuleStore
{
    private volatile IReadOnlyList<ThresholdRule> _current = [];

    public IReadOnlyList<ThresholdRule> Current => _current;

    public void Replace(IReadOnlyList<ThresholdRule> rules) => _current = rules;
}
