using Microsoft.Extensions.Options;
using MQTTnet;
using SenseGuard.Core.Interfaces;
using SenseGuard.Core.Mqtt;
using SenseGuard.Data;
using SenseGuard.Service.Alerts;

namespace SenseGuard.Service;

/// <summary>
/// Background service that connects to the MQTT broker, receives sensor readings,
/// checks them for alerts, saves them, and reloads the rules when the Dashboard edits them.
/// Automatically reconnects if the broker becomes unavailable.
/// </summary>
public sealed class MqttListenerWorker : BackgroundService
{
    private static readonly TimeSpan ReconnectDelay = TimeSpan.FromSeconds(5);

    private readonly ILogger<MqttListenerWorker> _logger;
    private readonly MqttSettings _settings;
    private readonly IReadingRepository _repository;
    private readonly AlertEngine _alertEngine;
    private readonly RuleRepository _ruleRepository;
    private readonly RuleStore _ruleStore;
    private readonly MqttClientFactory _factory = new();
    private readonly IMqttClient _client;

    public MqttListenerWorker(
        ILogger<MqttListenerWorker> logger,
        IOptions<MqttSettings> settings,
        IReadingRepository repository,
        AlertEngine alertEngine,
        RuleRepository ruleRepository,
        RuleStore ruleStore)
    {
        _logger = logger;
        _settings = settings.Value;
        _repository = repository;
        _alertEngine = alertEngine;
        _ruleRepository = ruleRepository;
        _ruleStore = ruleStore;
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
                .WithTopicFilter(_settings.TopicFilter)   // sensor readings
                .WithTopicFilter(MqttTopics.RulesChanged) // "the rules were edited, reload them"
                .Build();

            await _client.SubscribeAsync(subscribeOptions, cancellationToken);

            _logger.LogInformation(
                "Connected to MQTT broker at {Host}:{Port}, subscribed to '{Topic}' and rule changes",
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

        if (topic == MqttTopics.RulesChanged)
        {
            await ReloadRulesAsync();
            return;
        }

        var payload = e.ApplicationMessage.ConvertPayloadToString();

        if (!SensorReadingParser.TryParse(topic, payload, out var reading))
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
    /// Live reload: fetch the edited rules from the database and swap them in, without a restart.
    /// </summary>
    private async Task ReloadRulesAsync()
    {
        try
        {
            var rules = await _ruleRepository.GetAllAsync();
            _ruleStore.Replace(rules);
            _alertEngine.ReconcileWithRules();

            _logger.LogInformation("Rules reloaded from the database: {Count} rules active", rules.Count(r => r.IsEnabled));
        }
        catch (Exception ex)
        {
            // Keep running with the previous rules rather than with none.
            _logger.LogError(ex, "Could not reload rules; keeping the previous set");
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
