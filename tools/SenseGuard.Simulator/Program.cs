using System.Text;
using System.Text.Json;
using MQTTnet;
using SenseGuard.Simulator;

// Broker address: "localhost" by default, or pass an IP as the first argument.
var brokerHost = args.Length > 0 ? args[0] : "localhost";
var publishInterval = TimeSpan.FromSeconds(2);
var random = new Random();

SimulatedDevice[] devices =
[
    new("fridge1", "Pharmacy vaccine fridge",
        new SimulatedSensor("temperature", "°C", normalValue: 4.0, noise: 0.15, failureOffset: 8.0)),

    new("fridge2", "Pharmacy insulin fridge",
        new SimulatedSensor("temperature", "°C", normalValue: 5.0, noise: 0.15, failureOffset: 7.0)),

    new("serverroom", "University server room",
        new SimulatedSensor("temperature", "°C", normalValue: 24.0, noise: 0.3, failureOffset: 12.0),
        new SimulatedSensor("humidity", "%", normalValue: 50.0, noise: 1.0, failureOffset: 25.0)),

    new("coldstore", "Dairy cold storage",
        new SimulatedSensor("temperature", "°C", normalValue: -18.0, noise: 0.3, failureOffset: 14.0)),
];

var factory = new MqttClientFactory();
using var client = factory.CreateMqttClient();
var options = new MqttClientOptionsBuilder()
    .WithTcpServer(brokerHost, 1883)
    .WithClientId($"senseguard-simulator-{Environment.ProcessId}")
    .Build();

var running = true;
var statusLine = "Starting...";
var nextPublish = DateTime.UtcNow;

Console.OutputEncoding = Encoding.UTF8; // so "°C" displays correctly
Console.CursorVisible = false;
Render();

// Main loop: check the keyboard often, publish every few seconds.
while (running)
{
    while (Console.KeyAvailable)
    {
        HandleKey(Console.ReadKey(intercept: true));
        Render();
    }

    if (DateTime.UtcNow >= nextPublish)
    {
        await PublishAllAsync();
        Render();
        nextPublish = DateTime.UtcNow + publishInterval;
    }

    await Task.Delay(100);
}

if (client.IsConnected)
{
    await client.DisconnectAsync(new MqttClientDisconnectOptionsBuilder().Build());
}

Console.CursorVisible = true;

// ---------------------------------------------------------------------------

async Task PublishAllAsync()
{
    if (!client.IsConnected)
    {
        try
        {
            await client.ConnectAsync(options);
        }
        catch (Exception ex)
        {
            statusLine = $"Broker unreachable at {brokerHost}:1883 ({ex.Message}). Retrying...";
            return;
        }
    }

    try
    {
        var sent = 0;

        foreach (var device in devices)
        {
            if (device.IsOffline)
            {
                continue; // simulate a device that lost power or Wi-Fi
            }

            foreach (var sensor in device.Sensors)
            {
                var value = sensor.NextValue(device.IsFailing, random);
                var payload = JsonSerializer.Serialize(new { value });

                var message = new MqttApplicationMessageBuilder()
                    .WithTopic($"senseguard/{device.DeviceKey}/{sensor.SensorType}")
                    .WithPayload(payload)
                    .Build();

                await client.PublishAsync(message);
                sent++;
            }
        }

        statusLine = $"Connected to {brokerHost}:1883 | Sent {sent} readings at {DateTime.Now:HH:mm:ss}";
    }
    catch (Exception ex)
    {
        statusLine = $"Publish failed ({ex.Message}). Will reconnect...";
    }
}

void HandleKey(ConsoleKeyInfo key)
{
    var c = char.ToUpperInvariant(key.KeyChar);

    if (c == 'Q')
    {
        running = false;
    }
    else if (c is >= '1' and <= '9' && c - '1' < devices.Length)
    {
        var device = devices[c - '1'];
        device.IsFailing = !device.IsFailing;
    }
    else if (c is >= 'A' and <= 'I' && c - 'A' < devices.Length)
    {
        var device = devices[c - 'A'];
        device.IsOffline = !device.IsOffline;
    }
}

void Render()
{
    Console.Clear();
    Console.WriteLine("SenseGuard Device Simulator");
    Console.WriteLine(new string('=', 75));
    Console.WriteLine($"{"#",-3}{"Device",-12}{"Description",-26}{"Status",-10}Readings");
    Console.WriteLine(new string('-', 75));

    for (var i = 0; i < devices.Length; i++)
    {
        var d = devices[i];
        var readings = d.IsOffline
            ? "(not sending)"
            : string.Join("   ", d.Sensors.Select(s => $"{s.CurrentValue,6:F1} {s.Unit}"));

        Console.ForegroundColor = d.IsOffline ? ConsoleColor.DarkGray
                                : d.IsFailing ? ConsoleColor.Red
                                : ConsoleColor.Green;
        Console.WriteLine($"{i + 1,-3}{d.DeviceKey,-12}{d.Description,-26}{d.Status,-10}{readings}");
        Console.ResetColor();
    }

    Console.WriteLine(new string('-', 75));
    Console.WriteLine(statusLine);
    Console.WriteLine();
    Console.WriteLine("Keys:  [1-4] toggle failure   [A-D] toggle offline   [Q] quit");
}