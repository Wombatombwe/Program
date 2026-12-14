using System.Windows;
using ConfigMind.App.Hosting;
using ConfigMind.App.Navigation;
using ConfigMind.App.Services;
using ConfigMind.App.ViewModels;
using ConfigMind.App.Views;
using ConfigMind.Application;
using ConfigMind.Infrastructure;
using ConfigMind.Infrastructure.Logging;
using ConfigMind.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;

namespace ConfigMind.App;

/// <summary>
/// Composition root. This is the only place in the UI project that knows about Infrastructure.
/// </summary>
public partial class App : System.Windows.Application
{
    private IHost? _host;
    private GlobalExceptionHandler? _exceptionHandler;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var paths = AppPaths.ForCurrentUser();
        Log.Logger = LoggingConfiguration.CreateLogger(paths);

        try
        {
            _host = BuildHost(paths);
            _host.Start();

            // Bring ConfigMind's own database to the current schema (backed up first if it already exists).
            _host.Services.GetRequiredService<DatabaseMigrator>().Migrate();

            _exceptionHandler = _host.Services.GetRequiredService<GlobalExceptionHandler>();
            _exceptionHandler.Attach(this);

            Log.Information("ConfigMind started. Data directory: {DataDirectory}", paths.DataDirectory);

            var mainWindow = _host.Services.GetRequiredService<MainWindow>();
            MainWindow = mainWindow;
            mainWindow.Show();
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "ConfigMind failed to start");
            Log.CloseAndFlush();
            MessageBox.Show(
                $"ConfigMind не удалось запустить.\n\n{ex.Message}\n\nПодробности в журнале: {paths.LogDirectory}",
                "ConfigMind",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _exceptionHandler?.Detach(this);

        if (_host is not null)
        {
            _host.StopAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
            _host.Dispose();
        }

        Log.CloseAndFlush();
        base.OnExit(e);
    }

    private static IHost BuildHost(AppPaths paths)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            ContentRootPath = AppContext.BaseDirectory,
        });

        builder.Services.AddSerilog(dispose: false);

        builder.Services
            .AddApplication()
            .AddInfrastructure(paths);

        builder.Services.AddSingleton<GlobalExceptionHandler>();
        builder.Services.AddSingleton<NavigationService>();
        builder.Services.AddSingleton<IFolderPicker, FolderPicker>();

        builder.Services.AddSingleton<MainViewModel>();
        builder.Services.AddTransient<DashboardViewModel>();
        builder.Services.AddTransient<DiagnosticsViewModel>();
        builder.Services.AddSingleton<GamesViewModel>(); // keeps the last scan while switching pages
        builder.Services.AddSingleton<ConfigFilesViewModel>();
        builder.Services.AddSingleton<MainWindow>();

        return builder.Build();
    }
}
