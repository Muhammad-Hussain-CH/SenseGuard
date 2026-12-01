namespace SenseGuard.Simulator;

/// <summary>
/// Generates realistic sensor values using a mean-reverting random walk:
/// each tick the value moves gradually toward a target, plus small random noise,
/// just like a real sensor in a real room.
/// </summary>
public sealed class SimulatedSensor(
    string sensorType,
    string unit,
    double normalValue,
    double noise,
    double failureOffset)
{
    private const double ApproachRate = 0.10; // move 10% toward the target per tick
    private readonly double _normalValue = normalValue;

    public string SensorType { get; } = sensorType;
    public string Unit { get; } = unit;
    public double CurrentValue { get; private set; } = normalValue;

    public double NextValue(bool deviceFailing, Random random)
    {
        var target = deviceFailing ? _normalValue + failureOffset : _normalValue;

        // Gradual drift toward the target (e.g. a fridge slowly warming up).
        CurrentValue += (target - CurrentValue) * ApproachRate;

        // Small random jitter, like real sensor noise.
        CurrentValue += (random.NextDouble() * 2 - 1) * noise;

        return Math.Round(CurrentValue, 2);
    }
}