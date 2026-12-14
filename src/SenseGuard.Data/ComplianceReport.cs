namespace SenseGuard.Data;

public enum ComplianceStatus
{
    /// <summary>Readings exist and no incident was raised.</summary>
    Compliant,

    /// <summary>At least one out-of-range incident happened in the period.</summary>
    NeedsReview,

    /// <summary>The device sent no readings for this sensor in the period.</summary>
    NoData
}

/// <summary>One rule applied to one device, summarised over the report period.</summary>
public sealed record ComplianceRow(
    string DeviceKey,
    string DeviceName,
    string RuleName,
    string SensorType,
    string SafeRange,
    long Readings,
    double? Min,
    double? Average,
    double? Max,
    double? InRangePercent,
    int Incidents,
    TimeSpan TimeOutOfRange,
    TimeSpan LongestExcursion,
    ComplianceStatus Status);

/// <summary>How often a device went silent in the period.</summary>
public sealed record ConnectivityRow(string DeviceKey, string DeviceName, int OfflineEvents, DateTime? LastSeenUtc);

/// <summary>Everything a compliance report shows. Pure data: no formatting, no PDF.</summary>
public sealed record ComplianceReport(
    DateTime FromUtc,
    DateTime ToUtc,
    DateTime GeneratedUtc,
    IReadOnlyList<ComplianceRow> Rows,
    IReadOnlyList<ConnectivityRow> Connectivity)
{
    public long TotalReadings => Rows.Sum(r => r.Readings);

    public int TotalIncidents => Rows.Sum(r => r.Incidents);

    public int DevicesMonitored => Rows.Select(r => r.DeviceKey).Distinct().Count();

    public bool IsFullyCompliant => Rows.All(r => r.Status != ComplianceStatus.NeedsReview);
}
