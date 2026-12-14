using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SenseGuard.Core.Models;
using SenseGuard.Dashboard.Services;

namespace SenseGuard.Dashboard.ViewModels;

/// <summary>
/// The main window: navigation, theme switch, broker status, and toast notifications.
/// </summary>
public partial class ShellViewModel : ObservableObject
{
    private const int MaxToasts = 3;
    private static readonly TimeSpan ToastLifetime = TimeSpan.FromSeconds(6);
    private static readonly TimeSpan ToastFadeOut = TimeSpan.FromMilliseconds(250);

    private readonly ThemeService _themeService;

    public ShellViewModel(
        OverviewViewModel overview,
        LiveDataService liveData,
        ThemeService themeService,
        NavigationService navigation)
    {
        _themeService = themeService;

        // Icons are Segoe Fluent Icons glyph codes.
        NavigationItems =
        [
            new("Overview", "", overview),
            new("Devices", "", new PlaceholderViewModel("Devices", "Rename devices and set their locations.")),
            new("History", "", new PlaceholderViewModel("History", "Interactive charts of past readings.")),
            new("Alerts", "", new PlaceholderViewModel("Alerts", "A searchable log of every alert.")),
            new("Rules", "", new PlaceholderViewModel("Rules", "Edit safe ranges and alert durations.")),
            new("Settings", "", new PlaceholderViewModel("Settings", "Broker address and notification settings.")),
        ];

        ThemeOptions =
        [
            new(AppTheme.System, "", "Follow Windows"),
            new(AppTheme.Light, "", "Light"),
            new(AppTheme.Dark, "", "Dark"),
        ];

        CurrentPage = overview;
        SelectedItem = NavigationItems[0];
        SelectedThemeOption = ThemeOptions.First(option => option.Theme == themeService.SelectedTheme);
        IsBrokerConnected = liveData.IsConnected;

        navigation.NavigationRequested += ShowPage;
        navigation.BackRequested += ReturnToSelectedPage;

        liveData.ConnectionChanged += connected =>
            Application.Current?.Dispatcher.InvokeAsync(() => IsBrokerConnected = connected);

        liveData.AlertReceived += alert =>
            Application.Current?.Dispatcher.InvokeAsync(() => ShowToast(alert));
    }

    public ObservableCollection<NavigationItem> NavigationItems { get; }

    public IReadOnlyList<ThemeOption> ThemeOptions { get; }

    /// <summary>Pop-up notifications currently on screen (newest last, shown at the bottom).</summary>
    public ObservableCollection<ToastViewModel> Toasts { get; } = new();

    /// <summary>The page shown on the right: a sidebar page, or a sub-page like a device's detail view.</summary>
    [ObservableProperty]
    public partial ObservableObject CurrentPage { get; set; }

    [ObservableProperty]
    public partial NavigationItem SelectedItem { get; set; }

    [ObservableProperty]
    public partial ThemeOption SelectedThemeOption { get; set; }

    [ObservableProperty]
    public partial bool IsBrokerConnected { get; set; }

    /// <summary>Shows the page of the selected sidebar item (used by "back" and by sidebar clicks).</summary>
    public void ReturnToSelectedPage() => ShowPage(SelectedItem.Page);

    // Generated hooks: run automatically whenever these properties change.
    partial void OnSelectedItemChanged(NavigationItem value) => ShowPage(value.Page);

    partial void OnSelectedThemeOptionChanged(ThemeOption value) => _themeService.SetTheme(value.Theme);

    private void ShowPage(ObservableObject page)
    {
        if (ReferenceEquals(CurrentPage, page))
        {
            return;
        }

        var previous = CurrentPage;
        CurrentPage = page;

        // Sub-pages (like a device's detail view) clean up after themselves when left.
        (previous as IDisposable)?.Dispose();
    }

    // "async void" is acceptable here: a fire-and-forget UI action that nobody awaits.
    private async void ShowToast(Alert alert)
    {
        var toast = new ToastViewModel(alert);
        Toasts.Add(toast);

        // Never stack more than a few: the oldest one makes room.
        while (Toasts.Count > MaxToasts)
        {
            Toasts.RemoveAt(0);
        }

        await Task.Delay(ToastLifetime);
        await CloseToastAsync(toast);
    }

    /// <summary>Fades a toast out, then removes it. Bound to the ✕ button (as CloseToastCommand).</summary>
    [RelayCommand]
    private async Task CloseToastAsync(ToastViewModel toast)
    {
        if (!Toasts.Contains(toast) || toast.IsClosing)
        {
            return; // already gone, or already closing
        }

        toast.IsClosing = true; // the XAML trigger plays the fade-out animation
        await Task.Delay(ToastFadeOut);
        Toasts.Remove(toast);
    }
}

/// <summary>One entry in the sidebar: its label, icon, and the page it opens.</summary>
public sealed record NavigationItem(string Title, string Icon, ObservableObject Page);

/// <summary>One choice in the theme switch.</summary>
public sealed record ThemeOption(AppTheme Theme, string Icon, string Label);
