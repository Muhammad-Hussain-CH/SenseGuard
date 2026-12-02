using SenseGuard.Core.Models;

namespace SenseGuard.Data.Entities;

/// <summary>
/// One alert, stored permanently so the history survives restarts.
/// </summary>
public class AlertRecord
{
    public long Id { get; set; }

    public required string DeviceKey { get; set; }

    public required string IncidentKey { get; set; }

    public AlertSeverity Severity { get; set; }

    public required string Title { get; set; }

    public required string Message { get; set; }

    public DateTime TimestampUtc { get; set; }
}