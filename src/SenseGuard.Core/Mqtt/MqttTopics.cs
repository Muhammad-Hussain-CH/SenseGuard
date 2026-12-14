namespace SenseGuard.Core.Mqtt;

/// <summary>
/// MQTT topic names shared by the Service, the Dashboard and the devices.
/// </summary>
public static class MqttTopics
{
    /// <summary>All sensor readings: senseguard/{deviceId}/{sensorType}.</summary>
    public const string ReadingsFilter = "senseguard/#";

    /// <summary>Alert events published by the Service for dashboards.</summary>
    /// <remarks>Deliberately outside "senseguard/#", so the Service never mistakes an alert for a reading.</remarks>
    public const string Alerts = "senseguard-events/alerts";

    /// <summary>
    /// Sent by the Dashboard after the rules were edited. The Service then reloads them from the database.
    /// The message itself carries no rules: the database stays the single source of truth.
    /// </summary>
    public const string RulesChanged = "senseguard-events/rules-changed";
}
