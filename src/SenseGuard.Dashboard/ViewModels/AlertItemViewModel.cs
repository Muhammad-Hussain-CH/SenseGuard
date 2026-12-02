using SenseGuard.Core.Models;

namespace SenseGuard.Dashboard.ViewModels;

/// <summary>
/// One row in the "Recent alerts" list.
/// </summary>
public sealed class AlertItemViewModel(Alert alert)
{
    public string Title { get; } = alert.Title;

    public string Message { get; } = alert.Message;

    public bool IsCritical { get; } = alert.Severity == AlertSeverity.Critical;

    public string TimeText { get; } = FormatTime(alert.TimestampUtc);

    // Today's alerts show just the time; older ones also show the date.
    private static string FormatTime(DateTime utc)
    {
        var local = utc.ToLocalTime();
        return local.Date == DateTime.Today
            ? local.ToString("HH:mm")
            : local.ToString("d MMM, HH:mm");
    }
}