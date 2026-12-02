using System.Windows;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SenseGuard.Dashboard.Services;
using SenseGuard.Dashboard.ViewModels;
using SenseGuard.Data;

namespace SenseGuard.Dashboard;

public partial class App : Application
{
    private readonly IHost _host;

    public App()
    {
        var builder = Host.CreateApplicationBuilder();

        // Database (read-only use: the Service owns the schema and runs the migrations)
        builder.Services.AddDbContextFactory<SenseGuardDbContext>(options =>
            options.UseSqlite($"Data Source={DatabasePaths.DefaultDatabasePath}"));
        builder.Services.AddSingleton<AlertHistoryReader>();

        // Services
        builder.Services.AddSingleton<ThemeService>();
        builder.Services.AddSingleton<LiveDataService>();
        builder.Services.AddHostedService(provider => provider.GetRequiredService<LiveDataService>());

        // ViewModels and the window
        builder.Services.AddSingleton<OverviewViewModel>();
        builder.Services.AddSingleton<ShellViewModel>();
        builder.Services.AddSingleton<MainWindow>();

        _host = builder.Build();
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Apply the saved theme BEFORE the window appears, so it never flashes the wrong colors.
        _host.Services.GetRequiredService<ThemeService>().Initialize();

        // Show the window first, so the ViewModels exist before data starts flowing.
        _host.Services.GetRequiredService<MainWindow>().Show();

        // Load alert history BEFORE live data starts, so nothing is counted twice.
        await _host.Services.GetRequiredService<OverviewViewModel>().InitializeAsync();

        await _host.StartAsync();
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        await _host.StopAsync(TimeSpan.FromSeconds(2));
        _host.Dispose();
        base.OnExit(e);
    }
}