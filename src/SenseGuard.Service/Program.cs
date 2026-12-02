using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using SenseGuard.Core.Interfaces;
using SenseGuard.Core.Models;
using SenseGuard.Data;
using SenseGuard.Service;
using SenseGuard.Service.Alerts;

var builder = Host.CreateApplicationBuilder(args);

// Settings (appsettings.json + user secrets)
builder.Services.Configure<MqttSettings>(builder.Configuration.GetSection("Mqtt"));
builder.Services.Configure<AlertSettings>(builder.Configuration.GetSection("Alerts"));
builder.Services.Configure<NtfySettings>(builder.Configuration.GetSection("Ntfy"));

// Database
builder.Services.AddDbContextFactory<SenseGuardDbContext>(options =>
    options.UseSqlite($"Data Source={DatabasePaths.DefaultDatabasePath}"));
builder.Services.AddSingleton<IReadingRepository, ReadingRepository>();

// Alerts: the engine, its queue, and every delivery channel (in delivery order)
builder.Services.AddHttpClient();
builder.Services.AddSingleton(Channel.CreateUnbounded<Alert>());
builder.Services.AddSingleton<AlertEngine>();
builder.Services.AddSingleton<IAlertChannel, DatabaseAlertChannel>(); // permanent history
builder.Services.AddSingleton<IAlertChannel, MqttAlertChannel>();     // live dashboards
builder.Services.AddSingleton<IAlertChannel, NtfyAlertChannel>();     // phone notifications

// Background workers
builder.Services.AddHostedService<MqttListenerWorker>();
builder.Services.AddHostedService<OfflineMonitorWorker>();
builder.Services.AddHostedService<AlertDispatcherWorker>();

var host = builder.Build();

// Create or upgrade the database before the service starts receiving data.
var contextFactory = host.Services.GetRequiredService<IDbContextFactory<SenseGuardDbContext>>();
await using (var db = await contextFactory.CreateDbContextAsync())
{
    await db.Database.MigrateAsync();

    // WAL mode lets the Dashboard read the database while the Service is writing to it.
    await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;");
}

await host.RunAsync();