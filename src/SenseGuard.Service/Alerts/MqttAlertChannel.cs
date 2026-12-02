using System.Text.Json;
using Microsoft.Extensions.Options;
using MQTTnet;
using SenseGuard.Core.Interfaces;
using SenseGuard.Core.Models;
using SenseGuard.Core.Mqtt;

namespace SenseGuard.Service.Alerts;

/// <summary>
/// Publishes alerts over MQTT so every open dashboard updates instantly.
/// </summary>
public sealed class MqttAlertChannel(IOptions<MqttSettings> options) : IAlertChannel, IAsyncDisposable
{
    private readonly MqttSettings _settings = options.Value;
    private readonly MqttClientFactory _factory = new();
    private readonly SemaphoreSlim _connectLock = new(1, 1);
    private IMqttClient? _client;

    public string Name => "dashboard (MQTT)";

    public async Task SendAsync(Alert alert, CancellationToken cancellationToken = default)
    {
        var client = await GetConnectedClientAsync(cancellationToken);

        var message = new MqttApplicationMessageBuilder()
            .WithTopic(MqttTopics.Alerts)
            .WithPayload(JsonSerializer.Serialize(alert))
            .Build();

        await client.PublishAsync(message, cancellationToken);
    }

    /// <summary>Connects on first use, and reconnects if the connection was lost.</summary>
    private async Task<IMqttClient> GetConnectedClientAsync(CancellationToken cancellationToken)
    {
        await _connectLock.WaitAsync(cancellationToken);
        try
        {
            _client ??= _factory.CreateMqttClient();

            if (!_client.IsConnected)
            {
                var options = new MqttClientOptionsBuilder()
                    .WithTcpServer(_settings.Host, _settings.Port)
                    .WithClientId($"{_settings.ClientId}-alerts")
                    .Build();

                await _client.ConnectAsync(options, cancellationToken);
            }

            return _client;
        }
        finally
        {
            _connectLock.Release();
        }
    }

    public ValueTask DisposeAsync()
    {
        _client?.Dispose();
        _connectLock.Dispose();
        return ValueTask.CompletedTask;
    }
}