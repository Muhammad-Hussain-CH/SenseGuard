using SenseGuard.Core.Mqtt;
using Xunit;

namespace SenseGuard.Tests;

/// <summary>
/// The parser is the front door of the system: everything a device sends passes through it,
/// so it must accept good messages and reject bad ones without ever throwing.
/// </summary>
public class SensorReadingParserTests
{
    [Fact]
    public void Parses_a_valid_message()
    {
        var ok = SensorReadingParser.TryParse("senseguard/fridge1/temperature", "{\"value\":4.5}", out var reading);

        Assert.True(ok);
        Assert.NotNull(reading);
        Assert.Equal("fridge1", reading.DeviceId);
        Assert.Equal("temperature", reading.SensorType);
        Assert.Equal(4.5, reading.Value);
    }

    [Fact]
    public void Accepts_negative_values()
    {
        Assert.True(SensorReadingParser.TryParse("senseguard/coldstore/temperature", "{\"value\":-18.2}", out var reading));
        Assert.Equal(-18.2, reading!.Value);
    }

    [Theory]
    [InlineData("senseguard/fridge1", "{\"value\":4.5}")]                  // topic too short
    [InlineData("senseguard/fridge1/temperature/extra", "{\"value\":4.5}")] // topic too long
    [InlineData("senseguard/fridge1/temperature", "hello")]                 // not JSON
    [InlineData("senseguard/fridge1/temperature", "{}")]                    // no value
    [InlineData("senseguard/fridge1/temperature", "{\"value\":\"hot\"}")]   // value is not a number
    [InlineData("senseguard/fridge1/temperature", "")]                      // empty
    public void Rejects_malformed_messages_without_throwing(string topic, string payload)
    {
        var ok = SensorReadingParser.TryParse(topic, payload, out var reading);

        Assert.False(ok);
        Assert.Null(reading);
    }
}
