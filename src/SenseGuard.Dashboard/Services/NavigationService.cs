using CommunityToolkit.Mvvm.ComponentModel;

namespace SenseGuard.Dashboard.Services;

/// <summary>
/// Lets any ViewModel open a page or go back, without knowing about the main window.
/// </summary>
public sealed class NavigationService
{
    public event Action<ObservableObject>? NavigationRequested;

    public event Action? BackRequested;

    public void NavigateTo(ObservableObject page) => NavigationRequested?.Invoke(page);

    public void GoBack() => BackRequested?.Invoke();
}
