using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SenseGuard.Core.Models;
using SenseGuard.Dashboard.Services;
using SenseGuard.Data;

namespace SenseGuard.Dashboard.ViewModels;

/// <summary>
/// The Overview screen: status banner, summary tiles, live device cards and recent alerts.
/// </summary>
public partial class OverviewViewModel : ObservableObject
{
    private const int MaxRecentAlerts = 8;
    private static readonly TimeSpan OfflineAfter = TimeSpan.FromSeconds(30);

    private readonly AlertHistoryReader _alertHistory;
    private readonly NavigationService _navigation;
    private readonly Func<string, DeviceDetailViewModel> _createDeviceDetail;
    private readonly Dictionary<string, DeviceCardViewModel> _cardsByKey = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Alert> _activeIncidents = new();
    private readonly DispatcherTimer _timer;

    public OverviewViewModel(
        LiveDataService liveData,
        AlertHistoryReader alertHistory,
        NavigationService navigation,
        Func<string, DeviceDetailViewModel> createDeviceDetail)
    {
        _alertHistory = alertHistory;
        _navigation = navigation;
        _createDeviceDetail = createDeviceDetail;

        Subtitle = "Waiting for devices";
        OnlineSummary = "0 / 0";
        CurrentTimeText = DateTime.Now.ToString("ddd d MMM · HH:mm");
        BannerTitle = "All systems normal";
        BannerDetail = "Every device is reporting and within its safe range.";

        // Live data arrives on a background thread; UI objects may only be changed on the UI thread.
        liveData.ReadingReceived += reading =>
            Application.Current?.Dispatcher.InvokeAsync(() => OnReading(reading));
        liveData.AlertReceived += alert =>
            Application.Current?.Dispatcher.InvokeAsync(() => OnAlert(alert));

        // Once per second: update "seen X s ago", detect offline devices, refresh the clock.
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => RefreshAll();
        _timer.Start();
    }

    public ObservableCollection<DeviceCardViewModel> Devices { get; } = new();

    public ObservableCollection<AlertItemViewModel> RecentAlerts { get; } = new();

    [ObservableProperty]
    public partial string Subtitle { get; set; }

    [ObservableProperty]
    public partial string OnlineSummary { get; set; }

    [ObservableProperty]
    public partial int OfflineCount { get; set; }

    [ObservableProperty]
    public partial long ReadingsReceived { get; set; }

    [ObservableProperty]
    public partial string CurrentTimeText { get; set; }

    [ObservableProperty]
    public partial int ActiveAlertCount { get; set; }

    [ObservableProperty]
    public partial bool HasActiveAlerts { get; set; }

    [ObservableProperty]
    public partial string BannerTitle { get; set; }

    [ObservableProperty]
    public partial string BannerDetail { get; set; }

    /// <summary>
    /// Loads recent alerts and still-open incidents from the database,
    /// so a freshly opened dashboard immediately shows the true situation.
    /// </summary>
    public async Task InitializeAsync()
    {
        try
        {
            foreach (var alert in await _alertHistory.GetRecentAsync(MaxRecentAlerts))
            {
                RecentAlerts.Add(new AlertItemViewModel(alert));
            }

            foreach (var incident in await _alertHistory.GetActiveIncidentsAsync())
            {
                _activeIncidents[incident.IncidentKey] = incident;
            }
        }
        catch (Exception)
        {
            // The database may not exist yet (the Service creates it on first start).
            // The dashboard still works with live data only.
        }

        UpdateAlertSummary();
    }

    /// <summary>Opens the detail page for the clicked device card.</summary>
    [RelayCommand]
    private void OpenDevice(DeviceCardViewModel card) =>
        _navigation.NavigateTo(_createDeviceDetail(card.DeviceKey));

    private void OnReading(SensorReading reading)
    {
        if (!_cardsByKey.TryGetValue(reading.DeviceId, out var card))
        {
            card = new DeviceCardViewModel(reading.DeviceId);
            card.SetActiveIncident(HasRangeIncident(reading.DeviceId));
            _cardsByKey[reading.DeviceId] = card;
            InsertSorted(card);
        }

        card.ApplyReading(reading);
        ReadingsReceived++;
        UpdateSummary();
    }

    private void OnAlert(Alert alert)
    {
        RecentAlerts.Insert(0, new AlertItemViewModel(alert));
        while (RecentAlerts.Count > MaxRecentAlerts)
        {
            RecentAlerts.RemoveAt(RecentAlerts.Count - 1);
        }

        // Critical opens an incident, Info closes it.
        if (alert.Severity == AlertSeverity.Critical)
        {
            _activeIncidents[alert.IncidentKey] = alert;
        }
        else
        {
            _activeIncidents.Remove(alert.IncidentKey);
        }

        if (_cardsByKey.TryGetValue(alert.DeviceId, out var card))
        {
            card.SetActiveIncident(HasRangeIncident(alert.DeviceId));
        }

        UpdateAlertSummary();
    }

    // Out-of-range incidents make a card red. Offline incidents are shown by the card's own gray state.
    private bool HasRangeIncident(string deviceId) =>
        _activeIncidents.Values.Any(a => a.DeviceId == deviceId && !a.IsOfflineIncident);

    private void RefreshAll()
    {
        var now = DateTime.UtcNow;
        foreach (var card in Devices)
        {
            card.RefreshStatus(now, OfflineAfter);
        }

        CurrentTimeText = DateTime.Now.ToString("ddd d MMM · HH:mm");
        UpdateSummary();
    }

    private void UpdateSummary()
    {
        var online = Devices.Count(d => d.Status != DeviceStatus.Offline);
        OfflineCount = Devices.Count - online;
        OnlineSummary = $"{online} / {Devices.Count}";
        Subtitle = Devices.Count == 0
            ? "Waiting for devices"
            : $"{Devices.Count} devices · {online} online";
    }

    private void UpdateAlertSummary()
    {
        ActiveAlertCount = _activeIncidents.Count;
        HasActiveAlerts = ActiveAlertCount > 0;

        if (HasActiveAlerts)
        {
            BannerTitle = ActiveAlertCount == 1
                ? "1 issue needs attention"
                : $"{ActiveAlertCount} issues need attention";
            BannerDetail = string.Join("  ·  ", _activeIncidents.Values
                .OrderBy(a => a.TimestampUtc)
                .Select(a => a.Title));
        }
        else
        {
            BannerTitle = "All systems normal";
            BannerDetail = "Every device is reporting and within its safe range.";
        }
    }

    private void InsertSorted(DeviceCardViewModel card)
    {
        var index = 0;
        while (index < Devices.Count &&
               string.Compare(Devices[index].DeviceKey, card.DeviceKey, StringComparison.OrdinalIgnoreCase) < 0)
        {
            index++;
        }

        Devices.Insert(index, card);
    }
}
