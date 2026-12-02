using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using SenseGuard.Dashboard.Services;

namespace SenseGuard.Dashboard.ViewModels;

/// <summary>
/// The main window: sidebar navigation, theme switch, and broker connection status.
/// </summary>
public partial class ShellViewModel : ObservableObject
{
    private readonly ThemeService _themeService;

    public ShellViewModel(OverviewViewModel overview, LiveDataService liveData, ThemeService themeService)
    {
        _themeService = themeService;

        // Icons are Segoe Fluent Icons glyph codes.
        NavigationItems =
        [
            new("Overview", "\uE80F", overview),
            new("Devices", "\uE772", new PlaceholderViewModel("Devices", "Rename devices and set their locations.")),
            new("History", "\uE81C", new PlaceholderViewModel("History", "Interactive charts of past readings.")),
            new("Alerts", "\uEA8F", new PlaceholderViewModel("Alerts", "A searchable log of every alert.")),
            new("Rules", "\uE9E9", new PlaceholderViewModel("Rules", "Edit safe ranges and alert durations.")),
            new("Settings", "\uE713", new PlaceholderViewModel("Settings", "Broker address and notification settings.")),
        ];

        ThemeOptions =
        [
            new(AppTheme.System, "\uE7F4", "Follow Windows"),
            new(AppTheme.Light, "\uE706", "Light"),
            new(AppTheme.Dark, "\uE708", "Dark"),
        ];

        SelectedItem = NavigationItems[0];
        SelectedThemeOption = ThemeOptions.First(option => option.Theme == themeService.SelectedTheme);
        IsBrokerConnected = liveData.IsConnected;

        liveData.ConnectionChanged += connected =>
            Application.Current?.Dispatcher.InvokeAsync(() => IsBrokerConnected = connected);
    }

    public ObservableCollection<NavigationItem> NavigationItems { get; }

    public IReadOnlyList<ThemeOption> ThemeOptions { get; }

    [ObservableProperty]
    public partial NavigationItem SelectedItem { get; set; }

    [ObservableProperty]
    public partial ThemeOption SelectedThemeOption { get; set; }

    [ObservableProperty]
    public partial bool IsBrokerConnected { get; set; }

    // Generated hook: runs automatically whenever SelectedThemeOption changes.
    partial void OnSelectedThemeOptionChanged(ThemeOption value) => _themeService.SetTheme(value.Theme);
}

/// <summary>One entry in the sidebar: its label, icon, and the page it opens.</summary>
public sealed record NavigationItem(string Title, string Icon, ObservableObject Page);

/// <summary>One choice in the theme switch.</summary>
public sealed record ThemeOption(AppTheme Theme, string Icon, string Label);