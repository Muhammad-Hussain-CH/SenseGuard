using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SenseGuard.Dashboard.Services;
using SenseGuard.Dashboard.ViewModels;

namespace SenseGuard.Dashboard;

public partial class App : Application
{
    private readonly IHost _host;

    public App()
    {
        var builder = Host.CreateApplicationBuilder();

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

        // Show the window first, so the ViewModels are listening before data starts flowing.
        _host.Services.GetRequiredService<MainWindow>().Show();

        await _host.StartAsync();
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        await _host.StopAsync(TimeSpan.FromSeconds(2));
        _host.Dispose();
        base.OnExit(e);
    }
}