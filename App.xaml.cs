using ReHatsuonTool.Localization;
using ReHatsuonTool.ViewModels;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Threading;
using Python.Runtime;

namespace ReHatsuonTool;

public partial class App : Application
{
    private const string SingleInstanceMutexName = @"Local\ReHatsuonTool.SingleInstance";

    private Mutex? _singleInstanceMutex;

    static App()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        if (!AcquireSingleInstance())
        {
            MessageBox.Show(Texts.AlreadyRunning, Texts.WindowTitle,
                MessageBoxButton.OK, MessageBoxImage.Information);
            StartupUri = null;
            Shutdown();
            return;
        }

        // Never let an unexpected exception close the app silently.
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        base.OnStartup(e);
    }

    /// <summary>Prevents two instances from writing the same project / config at the same time.</summary>
    private bool AcquireSingleInstance()
    {
        _singleInstanceMutex = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out var createdNew);
        return createdNew;
    }

    private static bool _showingErrorDialog;

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogError(e.Exception);

        // With no window the app failed during startup: keeping it alive would leave a windowless
        // process holding the single-instance mutex. Let it terminate so OnExit runs.
        if (Application.Current?.MainWindow == null || _showingErrorDialog)
        {
            e.Handled = false;
            return;
        }

        _showingErrorDialog = true;
        try
        {
            MessageBox.Show(string.Format(Texts.UnexpectedError, e.Exception.Message),
                Texts.WindowTitle, MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _showingErrorDialog = false;
        }

        e.Handled = true;
    }

    private static void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        // The process is terminating and may have no usable UI: log instead of blocking on a dialog.
        if (e.ExceptionObject is Exception ex)
            LogError(ex);
    }

    private static void LogError(Exception ex)
    {
        Debug.WriteLine($"[Unhandled] {ex}");
        try
        {
            var directory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Re-Hatsuon-Tool");
            Directory.CreateDirectory(directory);
            File.AppendAllText(
                Path.Combine(directory, "error.log"),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}{Environment.NewLine}");
        }
        catch
        {
            // Logging must never fail the handler.
        }
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        e.SetObserved();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (MainWindow?.DataContext is MainViewModel vm)
            vm.CancelAsyncTasks();

        try { PythonEngine.Shutdown(); }
        catch { }

        try
        {
            _singleInstanceMutex?.ReleaseMutex();
            _singleInstanceMutex?.Dispose();
        }
        catch { }

        base.OnExit(e);
    }
}
