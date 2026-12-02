using CommunityToolkit.Mvvm.ComponentModel;

namespace SenseGuard.Dashboard.ViewModels;

/// <summary>
/// Temporary page for screens that will be built in later stages.
/// </summary>
public sealed class PlaceholderViewModel(string title, string description) : ObservableObject
{
    public string Title { get; } = title;
    public string Description { get; } = description;
}