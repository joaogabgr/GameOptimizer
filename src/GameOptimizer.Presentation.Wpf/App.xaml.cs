using System;
using System.IO;
using System.Runtime.Versioning;
using System.Windows;
using GameOptimizer.Infrastructure.DependencyInjection;
using GameOptimizer.Infrastructure.Persistence;
using GameOptimizer.Presentation.Wpf.Services;
using GameOptimizer.Presentation.Wpf.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

namespace GameOptimizer.Presentation.Wpf;

[SupportedOSPlatform("windows")]
public partial class App : System.Windows.Application
{
    public IHost Host { get; private set; } = null!;

    protected override async void OnStartup(StartupEventArgs e)
    {
        var logDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "GameOptimizer", "logs");
        Directory.CreateDirectory(logDir);

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .Enrich.FromLogContext()
            .Enrich.WithMachineName()
            .WriteTo.File(
                new CompactJsonFormatter(),
                Path.Combine(logDir, "ui-.json"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14)
            .CreateLogger();

        Host = Microsoft.Extensions.Hosting.Host.CreateDefaultBuilder()
            .UseSerilog()
            .ConfigureServices(services =>
            {
                services.AddGameOptimizer();
                services.AddSingleton<IDialogService, MessageBoxDialogService>();
                services.AddSingleton<DiagnosticViewModel>();
                services.AddSingleton<RulesViewModel>();
                services.AddSingleton<BloatwareViewModel>();
                services.AddSingleton<DriversViewModel>();
                services.AddSingleton<GamesViewModel>();
                services.AddSingleton<HistoryViewModel>();
                services.AddSingleton<MainWindowViewModel>();
                services.AddSingleton<MainWindow>();
            })
            .Build();

        try
        {
            await Host.Services.GetRequiredService<DatabaseInitializer>().EnsureReadyAsync();
        }
#pragma warning disable CA1031
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Log.Error(ex, "Falha ao inicializar banco de dados");
        }

        var window = Host.Services.GetRequiredService<MainWindow>();
        window.DataContext = Host.Services.GetRequiredService<MainWindowViewModel>();
        window.Show();

        base.OnStartup(e);
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        if (Host is not null)
        {
            await Host.StopAsync();
            Host.Dispose();
        }
        await Log.CloseAndFlushAsync();
        base.OnExit(e);
    }
}
