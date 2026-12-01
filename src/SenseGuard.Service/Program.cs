using SenseGuard.Service;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.Configure<MqttSettings>(builder.Configuration.GetSection("Mqtt"));
builder.Services.AddHostedService<MqttListenerWorker>();

var host = builder.Build();
host.Run();