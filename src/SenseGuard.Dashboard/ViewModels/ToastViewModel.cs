using CommunityToolkit.Mvvm.ComponentModel;
using SenseGuard.Core.Models;

namespace SenseGuard.Dashboard.ViewModels;

/// <summary>
/// One pop-up notification in the bottom-right corner.
/// </summary>
public partial class ToastViewModel(Alert alert) : ObservableObject
{
    public string Title { get; } = alert.Title;

    public string Message { get; } = alert.Message;

    public bool IsCritical { get; } = alert.Severity == AlertSeverity.Critical;

    /// <summary>Set to true just before removal, so the view can play its fade-out animation.</summary>
    [ObservableProperty]
    public partial bool IsClosing { get; set; }
}