using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using SenseGuard.Core.Models;
using SenseGuard.Dashboard.Services;

namespace SenseGuard.Dashboard.ViewModels;

/// <summary>
/// The Overview screen: summary tiles and one live card per device.
/// </summary>
public partial class OverviewViewModel : ObservableObject
{
    private static readonly TimeSpan OfflineAfter = TimeSpan.FromSeconds(30);

    private readonly Dictionary<string, DeviceCardViewModel> _cardsByKey = new(StringComparer.OrdinalIgnoreCase);
    private readonly DispatcherTimer _timer;

    public OverviewViewModel(LiveDataService liveData)
    {
        Subtitle = "Waiting for devices";
        OnlineSummary = "0 / 0";
        CurrentTimeText = DateTime.Now.ToString("ddd d MMM · HH:mm");

        // Readings arrive on a background thread; UI objects may only be changed on the UI thread.
        liveData.ReadingReceived += reading =>
            Application.Current?.Dispatcher.InvokeAsync(() => OnReading(reading));

        // Once per second: update "seen X s ago", detect offline devices, refresh the clock.
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => RefreshAll();
        _timer.Start();
    }

    public ObservableCollection<DeviceCardViewModel> Devices { get; } = new();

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

    private void OnReading(SensorReading reading)
    {
        if (!_cardsByKey.TryGetValue(reading.DeviceId, out var card))
        {
            card = new DeviceCardViewModel(reading.DeviceId);
            _cardsByKey[reading.DeviceId] = card;
            InsertSorted(card);
        }

        card.ApplyReading(reading);
        ReadingsReceived++;
        UpdateSummary();
    }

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