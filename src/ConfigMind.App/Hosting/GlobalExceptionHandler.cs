using System.Windows;
using System.Windows.Threading;
using ConfigMind.Application.Diagnostics;
using Microsoft.Extensions.Logging;

namespace ConfigMind.App.Hosting;

/// <summary>
/// Catches exceptions nothing else handled, logs them, records them for the diagnostics panel
/// and keeps the UI alive where that is safe.
/// </summary>
public sealed partial class GlobalExceptionHandler(IErrorJournal journal, ILogger<GlobalExceptionHandler> logger)
{
    public void Attach(System.Windows.Application application)
    {
        ArgumentNullException.ThrowIfNull(application);

        application.DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
    }

    public void Detach(System.Windows.Application application)
    {
        ArgumentNullException.ThrowIfNull(application);

        application.DispatcherUnhandledException -= OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException -= OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogUnhandled(e.Exception, "UI");
        journal.Record(e.Exception, "UI");

        // The UI thread survives: the failed action is abandoned, the window stays usable.
        e.Handled = true;

        MessageBox.Show(
            $"Произошла непредвиденная ошибка. Действие отменено, приложение продолжает работу.\n\n{e.Exception.Message}",
            "ConfigMind",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
    }

    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception)
        {
            LogFatal(exception, e.IsTerminating);
            journal.Record(exception, "AppDomain");
        }
    }

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        LogUnhandled(e.Exception, "Task");
        journal.Record(e.Exception, "Task");
        e.SetObserved();
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception from {Source}")]
    private partial void LogUnhandled(Exception exception, string source);

    [LoggerMessage(Level = LogLevel.Critical, Message = "Unhandled exception in AppDomain. Terminating: {IsTerminating}")]
    private partial void LogFatal(Exception exception, bool isTerminating);
}
