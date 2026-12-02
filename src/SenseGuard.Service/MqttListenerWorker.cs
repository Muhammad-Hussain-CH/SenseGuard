using SenseGuard.Service.Alerts;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.Extensions.Options;
using MQTTnet;
using SenseGuard.Core.Interfaces;
using SenseGuard.Core.Models;

namespace SenseGuard.Service;

/// <summary>
/// Background service that connects to the MQTT broker, subscribes to
/// SenseGuard topics, parses incoming messages, and saves them to the database.
/// Automatically reconnects if the broker becomes unavailable.
/// </summary>
public sealed class MqttListenerWorker : BackgroundService
{
    private static readonly TimeSpan ReconnectDelay = TimeSpan.FromSeconds(5);

    private readonly ILogger<MqttListenerWorker> _logger;
    private readonly MqttSettings _settings;
    private readonly IReadingRepository _repository;
    private readonly AlertEngine _alertEngine;
    private readonly MqttClientFactory _factory = new();
    private readonly IMqttClient _client;

    public MqttListenerWorker(
        ILogger<MqttListenerWorker> logger,
        IOptions<MqttSettings> settings,
        IReadingRepository repository,
        AlertEngine alertEngine)
    {
        _logger = logger;
        _settings = settings.Value;
        _repository = repository;
        _alertEngine = alertEngine;
        _client = _factory.CreateMqttClient();
        _client.ApplicationMessageReceivedAsync += OnMessageReceivedAsync;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Connection watchdog: every few seconds, reconnect if we've lost the broker.
        while (!stoppingToken.IsCancellationRequested)
        {
            if (!_client.IsConnected)
            {
                await TryConnectAsync(stoppingToken);
            }

            await Task.Delay(ReconnectDelay, stoppingToken);
        }
    }

    private async Task TryConnectAsync(CancellationToken cancellationToken)
    {
        try
        {
            var options = new MqttClientOptionsBuilder()
                .WithTcpServer(_settings.Host, _settings.Port)
                .WithClientId(_settings.ClientId)
                .Build();

            await _client.ConnectAsync(options, cancellationToken);

            var subscribeOptions = _factory.CreateSubscribeOptionsBuilder()
                .WithTopicFilter(_settings.TopicFilter)
                .Build();

            await _client.SubscribeAsync(subscribeOptions, cancellationToken);

            _logger.LogInformation(
                "Connected to MQTT broker at {Host}:{Port}, subscribed to '{Topic}'",
                _settings.Host, _settings.Port, _settings.TopicFilter);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(
                "Could not connect to MQTT broker: {Message}. Retrying in {Seconds} seconds...",
                ex.Message, ReconnectDelay.TotalSeconds);
        }
    }

    private async Task OnMessageReceivedAsync(MqttApplicationMessageReceivedEventArgs e)
    {
        var topic = e.ApplicationMessage.Topic;
        var payload = e.ApplicationMessage.ConvertPayloadToString();

        if (!TryParseReading(topic, payload, out var reading))
        {
            _logger.LogWarning("Ignored invalid message on '{Topic}': {Payload}", topic, payload);
            return;
        }

        // Check alerts FIRST: a database problem must never delay a safety warning.
        _alertEngine.ProcessReading(reading);

        try
        {
            await _repository.SaveAsync(reading);

            _logger.LogInformation(
                "Saved reading | Device: {Device} | Sensor: {Sensor} | Value: {Value}",
                reading.DeviceId, reading.SensorType, reading.Value);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save reading from {Device}", reading.DeviceId);
        }
    }

    /// <summary>
    /// Parses a topic like "senseguard/fridge1/temperature" with payload {"value": 4.5}.
    /// Returns false for anything malformed instead of crashing the service.
    /// </summary>
    private static bool TryParseReading(
        string topic, string payload, [NotNullWhen(true)] out SensorReading? reading)
    {
        reading = null;

        var parts = topic.Split('/');
        if (parts.Length != 3)
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(payload);

            if (!document.RootElement.TryGetProperty("value", out var valueElement) ||
                !valueElement.TryGetDouble(out var value))
            {
                return false;
            }

            reading = new SensorReading(parts[1], parts[2], value, DateTime.UtcNow);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);

        if (_client.IsConnected)
        {
            await _client.DisconnectAsync(
                new MqttClientDisconnectOptionsBuilder().Build(), cancellationToken);
        }

        _client.Dispose();
    }
}