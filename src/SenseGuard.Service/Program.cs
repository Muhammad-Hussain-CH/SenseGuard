using Microsoft.EntityFrameworkCore;
using SenseGuard.Core.Interfaces;
using SenseGuard.Data;
using SenseGuard.Service;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.Configure<MqttSettings>(builder.Configuration.GetSection("Mqtt"));

builder.Services.AddDbContextFactory<SenseGuardDbContext>(options =>
    options.UseSqlite($"Data Source={DatabasePaths.DefaultDatabasePath}"));

builder.Services.AddSingleton<IReadingRepository, ReadingRepository>();

builder.Services.AddHostedService<MqttListenerWorker>();

var host = builder.Build();

// Create or upgrade the database before the service starts receiving data.
var contextFactory = host.Services.GetRequiredService<IDbContextFactory<SenseGuardDbContext>>();
await using (var db = await contextFactory.CreateDbContextAsync())
{
    await db.Database.MigrateAsync();
}

await host.RunAsync();