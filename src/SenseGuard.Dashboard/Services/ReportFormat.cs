using SenseGuard.Core.Models;
using SenseGuard.Data;

namespace SenseGuard.Dashboard.Services;

/// <summary>
/// Turns report numbers into text. Shared by the on-screen preview and the PDF,
/// so both always show exactly the same values.
/// </summary>
public static class ReportFormat
{
    public static string Value(double? value, string sensorType) =>
        value is null ? "–" : $"{value:F1}{SensorUnits.For(sensorType)}";

    public static string Percent(double? value) => value is null ? "–" : $"{value:F1}%";

    public static string Count(long value) => value.ToString("N0");

    public static string Duration(TimeSpan duration) => duration.TotalSeconds switch
    {
        < 1 => "–",
        < 60 => $"{duration.TotalSeconds:F0} s",
        < 3600 => $"{(int)duration.TotalMinutes} min",
        _ => $"{(int)duration.TotalHours} h {duration.Minutes:D2} min"
    };

    public static string Status(ComplianceStatus status) => status switch
    {
        ComplianceStatus.Compliant => "Compliant",
        ComplianceStatus.NeedsReview => "Needs review",
        _ => "No data"
    };

    public static string LocalTime(DateTime utc) => utc.ToLocalTime().ToString("d MMM yyyy, HH:mm");
}
