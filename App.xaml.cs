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
        var mutex = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out var createdNew);
        if (createdNew)
        {
            _singleInstanceMutex = mutex;
            return true;
        }

        // The previous instance may still be releasing the lock while it finalizes Python. Wait
        // briefly instead of rejecting a relaunch for a window the user has just closed.
        try
        {
            if (mutex.WaitOne(TimeSpan.FromSeconds(2)))
            {
                _singleInstanceMutex = mutex;
                return true;
            }
        }
        catch (AbandonedMutexException)
        {
            // The previous process died while holding it; ownership is granted to us.
            _singleInstanceMutex = mutex;
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            // Fall through to the normal "already running" path.
        }

        mutex.Dispose();
        return false;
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

    /// <summary>
    /// True while Windows is logging off / shutting down. The unsaved-lines prompt must not
    /// block a system shutdown with a modal dialog, so the window skips it then.
    /// </summary>
    public static bool IsSessionEnding { get; private set; }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        IsSessionEnding = true;
        base.OnSessionEnding(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // Release the single-instance lock first: Python shutdown can take a moment, and a relaunch
        // right after closing the window must not be rejected as "already running".
        ReleaseSingleInstance();

        if (MainWindow?.DataContext is MainViewModel vm)
            vm.CancelAsyncTasks();

        try { PythonEngine.Shutdown(); }
        catch { }

        base.OnExit(e);
    }

    private void ReleaseSingleInstance()
    {
        var mutex = _singleInstanceMutex;
        _singleInstanceMutex = null;
        if (mutex == null) return;

        try { mutex.ReleaseMutex(); } catch { }
        try { mutex.Dispose(); } catch { }
    }
}
