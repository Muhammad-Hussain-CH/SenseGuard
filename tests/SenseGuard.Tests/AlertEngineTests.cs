using System.Threading.Channels;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SenseGuard.Core.Models;
using SenseGuard.Service.Alerts;
using Xunit;

namespace SenseGuard.Tests;

/// <summary>
/// Tests for the alert engine: the most important logic in SenseGuard.
/// Time is passed in explicitly with each reading, so the tests run instantly and never depend on the clock.
/// </summary>
public class AlertEngineTests
{
    private static readonly DateTime Start = new(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);

    private static ThresholdRule FridgeRule() => new()
    {
        Name = "Vaccine fridge",
        DeviceId = "fridge1",
        SensorType = "temperature",
        Min = 2,
        Max = 8,
        DurationSeconds = 10
    };

    private static (AlertEngine Engine, Channel<Alert> Queue, RuleStore Rules) CreateEngine(params ThresholdRule[] rules)
    {
        var store = new RuleStore();
        store.Replace(rules);
        var queue = Channel.CreateUnbounded<Alert>();
        var settings = Options.Create(new AlertSettings { OfflineAfterSeconds = 30 });
        var engine = new AlertEngine(settings, store, queue, NullLogger<AlertEngine>.Instance);
        return (engine, queue, store);
    }

    private static SensorReading Reading(double value, int secondsFromStart, string device = "fridge1") =>
        new(device, "temperature", value, Start.AddSeconds(secondsFromStart));

    private static List<Alert> Drain(Channel<Alert> queue)
    {
        var alerts = new List<Alert>();
        while (queue.Reader.TryRead(out var alert))
        {
            alerts.Add(alert);
        }
        return alerts;
    }

    [Fact]
    public void Normal_readings_raise_no_alerts()
    {
        var (engine, queue, _) = CreateEngine(FridgeRule());

        for (var t = 0; t <= 60; t += 2)
        {
            engine.ProcessReading(Reading(4.5, t));
        }

        Assert.Empty(Drain(queue));
    }

    [Fact]
    public void Brief_spike_shorter_than_the_delay_is_ignored()
    {
        // A fridge door opened for a few seconds: out of range, but not for 10 seconds.
        var (engine, queue, _) = CreateEngine(FridgeRule());

        engine.ProcessReading(Reading(9.0, 0));
        engine.ProcessReading(Reading(9.5, 4));
        engine.ProcessReading(Reading(5.0, 8));

        Assert.Empty(Drain(queue));
    }

    [Fact]
    public void Sustained_breach_raises_exactly_one_critical_alert()
    {
        var (engine, queue, _) = CreateEngine(FridgeRule());

        // One minute above 8°C, a reading every 2 seconds: 31 bad readings, but only ONE alert.
        for (var t = 0; t <= 60; t += 2)
        {
            engine.ProcessReading(Reading(11.0, t));
        }

        var alert = Assert.Single(Drain(queue));
        Assert.Equal(AlertSeverity.Critical, alert.Severity);
        Assert.Equal("fridge1", alert.DeviceId);
        Assert.Equal("Vaccine fridge|fridge1", alert.IncidentKey);
    }

    [Fact]
    public void Value_below_minimum_is_also_a_breach()
    {
        var (engine, queue, _) = CreateEngine(FridgeRule());

        engine.ProcessReading(Reading(0.5, 0));
        engine.ProcessReading(Reading(0.4, 12));

        Assert.Equal(AlertSeverity.Critical, Assert.Single(Drain(queue)).Severity);
    }

    [Fact]
    public void Recovery_after_an_alert_sends_back_to_normal_for_the_same_incident()
    {
        var (engine, queue, _) = CreateEngine(FridgeRule());

        engine.ProcessReading(Reading(11.0, 0));
        engine.ProcessReading(Reading(11.0, 12)); // alert
        engine.ProcessReading(Reading(5.0, 20));  // recovery

        var alerts = Drain(queue);
        Assert.Equal(2, alerts.Count);
        Assert.Equal(AlertSeverity.Critical, alerts[0].Severity);
        Assert.Equal(AlertSeverity.Info, alerts[1].Severity);
        Assert.Equal(alerts[0].IncidentKey, alerts[1].IncidentKey);
    }

    [Fact]
    public void Rule_for_another_device_is_not_applied()
    {
        var (engine, queue, _) = CreateEngine(FridgeRule());

        engine.ProcessReading(Reading(20.0, 0, device: "fridge2"));
        engine.ProcessReading(Reading(20.0, 30, device: "fridge2"));

        Assert.Empty(Drain(queue));
    }

    [Fact]
    public void Wildcard_rule_applies_to_every_device()
    {
        var rule = FridgeRule();
        rule.DeviceId = "*";
        var (engine, queue, _) = CreateEngine(rule);

        engine.ProcessReading(Reading(20.0, 0, device: "anyfridge"));
        engine.ProcessReading(Reading(20.0, 30, device: "anyfridge"));

        Assert.Equal("anyfridge", Assert.Single(Drain(queue)).DeviceId);
    }

    [Fact]
    public void Disabled_rule_is_ignored()
    {
        var rule = FridgeRule();
        rule.IsEnabled = false;
        var (engine, queue, _) = CreateEngine(rule);

        engine.ProcessReading(Reading(20.0, 0));
        engine.ProcessReading(Reading(20.0, 30));

        Assert.Empty(Drain(queue));
    }

    [Fact]
    public void Silent_device_is_reported_offline_once_then_back_online()
    {
        var (engine, queue, _) = CreateEngine(FridgeRule());

        engine.ProcessReading(Reading(4.5, 0));
        engine.CheckOfflineDevices(Start.AddSeconds(31));
        engine.CheckOfflineDevices(Start.AddSeconds(60)); // still silent: no duplicate alert
        engine.ProcessReading(Reading(4.5, 90));          // back

        var alerts = Drain(queue);
        Assert.Equal(2, alerts.Count);
        Assert.Equal(AlertSeverity.Critical, alerts[0].Severity);
        Assert.True(alerts[0].IsOfflineIncident);
        Assert.Equal(AlertSeverity.Info, alerts[1].Severity);
        Assert.True(alerts[1].IsOfflineIncident);
    }

    [Fact]
    public void Incident_restored_after_a_restart_is_closed_by_the_next_normal_reading()
    {
        // The bug we fixed: after a Service restart, an open incident must still be closed properly.
        var (engine, queue, _) = CreateEngine(FridgeRule());
        var openIncident = new Alert("fridge1", "Vaccine fridge|fridge1", AlertSeverity.Critical,
            "Vaccine fridge: out of range", "", Start);

        engine.RestoreOpenIncidents([openIncident]);
        engine.ProcessReading(Reading(4.5, 60));

        var alert = Assert.Single(Drain(queue));
        Assert.Equal(AlertSeverity.Info, alert.Severity);
        Assert.Equal("Vaccine fridge|fridge1", alert.IncidentKey);
    }

    [Fact]
    public void Deleting_a_rule_closes_its_open_incident()
    {
        var (engine, queue, rules) = CreateEngine(FridgeRule());
        engine.ProcessReading(Reading(11.0, 0));
        engine.ProcessReading(Reading(11.0, 12));
        Drain(queue); // discard the Critical alert

        rules.Replace([]);           // the rule was deleted in the Rules screen
        engine.ReconcileWithRules(); // what the Service does after "rules-changed"

        var alert = Assert.Single(Drain(queue));
        Assert.Equal(AlertSeverity.Info, alert.Severity);
        Assert.Contains("closed", alert.Title);
    }
}
