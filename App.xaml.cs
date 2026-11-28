using ReHatsuonTool.Localization;
using ReHatsuonTool.ViewModels;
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

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(string.Format(Texts.UnexpectedError, e.Exception.Message),
            Texts.WindowTitle, MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }

    private static void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
        {
            MessageBox.Show(string.Format(Texts.UnexpectedError, ex.Message),
                Texts.WindowTitle, MessageBoxButton.OK, MessageBoxImage.Error);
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
