using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MQTTnet;
using SenseGuard.Core.Models;
using SenseGuard.Core.Mqtt;

namespace SenseGuard.Dashboard.Services;

/// <summary>
/// Subscribes to live readings and alerts over MQTT so the dashboard updates instantly,
/// and publishes notifications (like "rules changed") to the Service.
/// Reconnects automatically if the broker becomes unavailable.
/// </summary>
public sealed class LiveDataService : BackgroundService
{
    // These move to the Settings screen later.
    private const string BrokerHost = "localhost";
    private const int BrokerPort = 1883;
    private static readonly TimeSpan ReconnectDelay = TimeSpan.FromSeconds(5);

    private readonly ILogger<LiveDataService> _logger;
    private readonly MqttClientFactory _factory = new();
    private readonly IMqttClient _client;

    /// <summary>Raised on a background thread for every valid reading.</summary>
    public event Action<SensorReading>? ReadingReceived;

    /// <summary>Raised on a background thread for every alert from the Service.</summary>
    public event Action<Alert>? AlertReceived;

    /// <summary>Raised on a background thread when the broker connection changes.</summary>
    public event Action<bool>? ConnectionChanged;

    public bool IsConnected => _client.IsConnected;

    public LiveDataService(ILogger<LiveDataService> logger)
    {
        _logger = logger;
        _client = _factory.CreateMqttClient();
        _client.ApplicationMessageReceivedAsync += OnMessageReceivedAsync;
        _client.DisconnectedAsync += _ =>
        {
            ConnectionChanged?.Invoke(false);
            return Task.CompletedTask;
        };
    }

    /// <summary>Publishes a message to the broker. Throws if the broker is not connected.</summary>
    public async Task PublishAsync(string topic, string payload)
    {
        if (!_client.IsConnected)
        {
            throw new InvalidOperationException("The dashboard is not connected to the MQTT broker.");
        }

        var message = new MqttApplicationMessageBuilder()
            .WithTopic(topic)
            .WithPayload(payload)
            .Build();

        await _client.PublishAsync(message);
    }

    // Run the connection loop on a background thread so it never touches the UI thread.
    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        Task.Run(() => KeepConnectedAsync(stoppingToken), stoppingToken);

    private async Task KeepConnectedAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            if (!_client.IsConnected)
            {
                try
                {
                    var options = new MqttClientOptionsBuilder()
                        .WithTcpServer(BrokerHost, BrokerPort)
                        .WithClientId($"senseguard-dashboard-{Environment.ProcessId}")
                        .Build();

                    await _client.ConnectAsync(options, stoppingToken);

                    var subscribeOptions = _factory.CreateSubscribeOptionsBuilder()
                        .WithTopicFilter(MqttTopics.ReadingsFilter)
                        .WithTopicFilter(MqttTopics.Alerts)
                        .Build();

                    await _client.SubscribeAsync(subscribeOptions, stoppingToken);
                    ConnectionChanged?.Invoke(true);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogWarning("Dashboard could not connect to the broker: {Message}", ex.Message);
                }
            }

            await Task.Delay(ReconnectDelay, stoppingToken);
        }
    }

    private Task OnMessageReceivedAsync(MqttApplicationMessageReceivedEventArgs e)
    {
        var topic = e.ApplicationMessage.Topic;
        var payload = e.ApplicationMessage.ConvertPayloadToString();

        if (topic == MqttTopics.Alerts)
        {
            try
            {
                var alert = JsonSerializer.Deserialize<Alert>(payload);
                if (alert is not null)
                {
                    AlertReceived?.Invoke(alert);
                }
            }
            catch (JsonException ex)
            {
                _logger.LogWarning("Ignored malformed alert message: {Message}", ex.Message);
            }
        }
        else if (SensorReadingParser.TryParse(topic, payload, out var reading))
        {
            ReadingReceived?.Invoke(reading);
        }

        return Task.CompletedTask;
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);

        if (_client.IsConnected)
        {
            await _client.DisconnectAsync(new MqttClientDisconnectOptionsBuilder().Build(), cancellationToken);
        }

        _client.Dispose();
    }
}
