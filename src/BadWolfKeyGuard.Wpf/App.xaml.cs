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
        bool startInTray = e.Args.Contains("--tray", StringComparer.OrdinalIgnoreCase);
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
            if (!startInTray)
                MessageBox.Show("BadWolfKeyGuard is already running. Open it from the notification area.",
                    "BadWolfKeyGuard", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        var window = new MainWindow();
        MainWindow = window;
        window.Start(startInTray);
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        if (MainWindow is MainWindow window)
            window.AllowExit();
        base.OnSessionEnding(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_ownsMutex)
            _instance?.ReleaseMutex();

        _instance?.Dispose();
        base.OnExit(e);
    }
}
