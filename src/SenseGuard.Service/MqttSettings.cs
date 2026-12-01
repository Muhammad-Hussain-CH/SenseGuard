namespace SenseGuard.Service;

/// <summary>
/// MQTT connection settings, loaded from appsettings.json.
/// </summary>
public sealed class MqttSettings
{
    public string Host { get; init; } = "localhost";
    public int Port { get; init; } = 1883;
    public string ClientId { get; init; } = "senseguard-service";
    public string TopicFilter { get; init; } = "senseguard/#";
}