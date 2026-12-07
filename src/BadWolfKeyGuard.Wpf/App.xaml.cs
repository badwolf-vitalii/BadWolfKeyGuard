using System.Threading;
using System.Windows;

namespace BadWolfKeyGuard.Wpf;

public partial class App : Application
{
    private Mutex? _instance;
    private bool _ownsMutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _instance = new Mutex(false, @"Local\BadWolfKeyGuard.SingleInstance");
        try
        {
            _ownsMutex = _instance.WaitOne(0);
        }
        catch (AbandonedMutexException)
        {
            _ownsMutex = true;
        }

        if (!_ownsMutex)
        {
            MessageBox.Show("BadWolfKeyGuard is already running.",
                "BadWolfKeyGuard", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        MainWindow = new MainWindow();
        MainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_ownsMutex)
            _instance?.ReleaseMutex();

        _instance?.Dispose();
        base.OnExit(e);
    }
}
