namespace SenseGuard.Core.Models;

/// <summary>
/// A notification about a problem (or its resolution) on a device.
/// </summary>
public sealed record Alert(
    string DeviceId,
    AlertSeverity Severity,
    string Title,
    string Message,
    DateTime TimestampUtc);