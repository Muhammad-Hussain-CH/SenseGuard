using System.Text.Json.Serialization;

namespace SenseGuard.Core.Models;

/// <summary>
/// A notification about a problem (or its resolution) on a device.
/// Alerts with the same IncidentKey belong to one incident:
/// a Critical alert opens it, an Info alert closes it.
/// </summary>
public sealed record Alert(
    string DeviceId,
    string IncidentKey,
    AlertSeverity Severity,
    string Title,
    string Message,
    DateTime TimestampUtc)
{
    /// <summary>Incident keys for "device stopped sending" start with this prefix.</summary>
    public const string OfflineIncidentPrefix = "offline|";

    [JsonIgnore]
    public bool IsOfflineIncident => IncidentKey.StartsWith(OfflineIncidentPrefix, StringComparison.Ordinal);
}