namespace SenseGuard.Service.Alerts;

/// <summary>
/// Every few seconds, asks the alert engine to check for devices that have gone silent.
/// </summary>
public sealed class OfflineMonitorWorker(AlertEngine alertEngine) : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(CheckInterval);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            alertEngine.CheckOfflineDevices(DateTime.UtcNow);
        }
    }
}