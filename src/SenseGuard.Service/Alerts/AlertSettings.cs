using SenseGuard.Core.Models;

namespace SenseGuard.Service.Alerts;

/// <summary>
/// Alert configuration, loaded from the "Alerts" section of appsettings.json.
/// </summary>
public sealed class AlertSettings
{
    /// <summary>A device is considered offline after this many seconds of silence.</summary>
    public int OfflineAfterSeconds { get; set; } = 120;

    /// <summary>
    /// Default rules, copied into the database the first time the Service starts.
    /// After that, the database is the source of truth and these are ignored.
    /// </summary>
    public List<ThresholdRule> Rules { get; set; } = new();
}
