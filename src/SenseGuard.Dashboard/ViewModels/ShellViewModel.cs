using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using SenseGuard.Dashboard.Services;

namespace SenseGuard.Dashboard.ViewModels;

/// <summary>
/// The main window: sidebar navigation and broker connection status.
/// </summary>
public partial class ShellViewModel : ObservableObject
{
    public ShellViewModel(OverviewViewModel overview, LiveDataService liveData)
    {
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

        SelectedItem = NavigationItems[0];
        IsBrokerConnected = liveData.IsConnected;

        liveData.ConnectionChanged += connected =>
            Application.Current?.Dispatcher.InvokeAsync(() => IsBrokerConnected = connected);
    }

    public ObservableCollection<NavigationItem> NavigationItems { get; }

    [ObservableProperty]
    public partial NavigationItem SelectedItem { get; set; }
        [ObservableProperty]
    public partial bool IsBrokerConnected { get; set; }
}

/// <summary>One entry in the sidebar: its label, icon, and the page it opens.</summary>
public sealed record NavigationItem(string Title, string Icon, ObservableObject Page);