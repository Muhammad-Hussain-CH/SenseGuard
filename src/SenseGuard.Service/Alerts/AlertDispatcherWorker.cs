using System.Threading.Channels;
using SenseGuard.Core.Interfaces;
using SenseGuard.Core.Models;

namespace SenseGuard.Service.Alerts;

/// <summary>
/// Takes alerts from the queue and sends each one through every registered channel.
/// A failure in one channel never stops the others.
/// </summary>
public sealed class AlertDispatcherWorker(
    Channel<Alert> alertQueue,
    IEnumerable<IAlertChannel> channels,
    ILogger<AlertDispatcherWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var alert in alertQueue.Reader.ReadAllAsync(stoppingToken))
        {
            foreach (var channel in channels)
            {
                try
                {
                    await channel.SendAsync(alert, stoppingToken);
                    logger.LogInformation("Alert delivered via {Channel}: {Title}", channel.Name, alert.Title);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Failed to deliver alert via {Channel}: {Title}", channel.Name, alert.Title);
                }
            }
        }
    }
}