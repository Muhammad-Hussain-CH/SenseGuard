using SenseGuard.Core.Models;
using Xunit;

namespace SenseGuard.Tests;

public class ThresholdRuleTests
{
    [Theory]
    [InlineData(1.9, true)]   // below Min
    [InlineData(2.0, false)]  // exactly Min is allowed
    [InlineData(5.0, false)]
    [InlineData(8.0, false)]  // exactly Max is allowed
    [InlineData(8.1, true)]   // above Max
    public void Range_with_min_and_max(double value, bool violated)
    {
        var rule = new ThresholdRule { Min = 2, Max = 8 };

        Assert.Equal(violated, rule.IsViolatedBy(value));
        Assert.Equal(!violated, rule.IsWithinRange(value));
    }

    [Theory]
    [InlineData(-100, false)]
    [InlineData(30, false)]
    [InlineData(30.1, true)]
    public void Rule_with_only_a_maximum(double value, bool violated)
    {
        var rule = new ThresholdRule { Max = 30 };

        Assert.Equal(violated, rule.IsViolatedBy(value));
    }

    [Theory]
    [InlineData(2.0, 8.0, "2.0 to 8.0°C")]
    [InlineData(null, 30.0, "at most 30.0°C")]
    [InlineData(30.0, null, "at least 30.0°C")]
    public void Describes_its_range_in_plain_words(double? min, double? max, string expected)
    {
        var rule = new ThresholdRule { Min = min, Max = max };

        Assert.Equal(expected, rule.DescribeRange("°C"));
    }

    [Fact]
    public void Device_and_sensor_matching_ignores_letter_case()
    {
        var rule = new ThresholdRule { DeviceId = "Fridge1", SensorType = "Temperature" };

        Assert.True(rule.AppliesTo("fridge1", "temperature"));
        Assert.False(rule.AppliesTo("fridge2", "temperature"));
        Assert.False(rule.AppliesTo("fridge1", "humidity"));
    }
}
