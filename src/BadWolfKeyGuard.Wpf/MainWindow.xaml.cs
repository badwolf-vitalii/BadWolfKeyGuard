using System.ComponentModel;
using System.Globalization;
using System.Security;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shapes;
using System.Windows.Threading;
using BadWolfKeyGuard.Core;
using BadWolfKeyGuard.Wpf.Services;

namespace BadWolfKeyGuard.Wpf;

public partial class MainWindow : Window
{
    private readonly KeyboardDebouncer _debouncer;
    private readonly KeyboardHook _hook;
    private readonly DispatcherTimer _refreshTimer;
    private AppSettings _settings;
    private TrayController? _tray;
    private bool _started;
    private bool _failed;
    private bool _exitRequested;
    private bool _closed;
    private KeyStatistics[] _previous = [];

    public MainWindow()
    {
        _settings = SettingsStore.Load(out var loadError);
        _debouncer = new KeyboardDebouncer(new DebounceSettings(_settings.FilteringEnabled, _settings.IntervalMilliseconds));
        _hook = new KeyboardHook(_debouncer);

        ThemeManager.Apply(_settings.DarkTheme);
        InitializeComponent();
        SourceInitialized += (_, _) => ThemeManager.ApplyTitleBar(this, _settings.DarkTheme);

        VersionText.Text = $"v{typeof(MainWindow).Assembly.GetName().Version?.ToString(3)}";
        EnabledCheckBox.IsChecked = _settings.FilteringEnabled;
        IntervalBox.Text = _settings.IntervalMilliseconds.ToString(CultureInfo.InvariantCulture);
        CloseCheckBox.IsChecked = _settings.CloseToTray;
        MinimizeCheckBox.IsChecked = _settings.MinimizeToTray;
        UpdateThemeButton();
        ShowNotice(loadError);

        try
        {
            StartupCheckBox.IsChecked = WindowsStartup.IsEnabled();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or SecurityException)
        {
            StartupCheckBox.IsEnabled = false;
            ShowNotice($"Windows startup could not be read: {ex.Message}");
        }

        _refreshTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(500)
        };
        _refreshTimer.Tick += (_, _) => RefreshStatistics();
    }

    internal void Start(bool startInTray)
    {
        if (_started || _failed)
            return;

        try
        {
            _tray = new TrayController(Dispatcher, RestoreFromTray, ToggleFromTray, ExitApplication);
            Icon = _tray.CreateWindowIcon();
        }
        catch (Exception ex)
        {
            _tray?.Dispose();
            _tray = null;
            HideButton.IsEnabled = false;
            CloseCheckBox.IsEnabled = false;
            MinimizeCheckBox.IsEnabled = false;
            ShowNotice($"Notification area unavailable: {ex.Message}");
        }

        try
        {
            _hook.Start();
            _started = true;
            UpdateStatus();
            _refreshTimer.Start();
        }
        catch (Win32Exception ex)
        {
            SetFailure($"Keyboard monitor could not start: {ex.Message}");
        }

        if (!startInTray || _tray is null || _failed)
            RestoreFromTray();
    }

    private void FilterChanged(object sender, RoutedEventArgs e)
        => SetFiltering(EnabledCheckBox.IsChecked == true);

    private void ToggleFromTray()
    {
        if (_started && !_failed && !_closed)
            SetFiltering(!_settings.FilteringEnabled);
    }

    private void SetFiltering(bool enabled)
    {
        if (!_started || _failed)
            return;

        _settings = _settings with { FilteringEnabled = enabled };
        EnabledCheckBox.IsChecked = enabled;
        ApplyFilter();
        SaveSettings();
    }

    private void ApplyClick(object sender, RoutedEventArgs e) => ApplyInterval();

    private void IntervalKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            ApplyInterval();
            e.Handled = true;
        }
    }

    private void ApplyInterval()
    {
        if (!_started || _failed)
            return;

        if (!int.TryParse(IntervalBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ||
            value < 0 || value > DebounceSettings.MaximumIntervalMilliseconds)
        {
            ShowNotice($"Enter an interval from 0 to {DebounceSettings.MaximumIntervalMilliseconds} ms. Current interval: {_settings.IntervalMilliseconds} ms.");
            return;
        }

        _settings = _settings with { IntervalMilliseconds = value };
        IntervalBox.Text = value.ToString(CultureInfo.InvariantCulture);
        ApplyFilter();
        SaveSettings();
    }

    private void ApplyFilter()
    {
        _debouncer.UpdateSettings(new DebounceSettings(_settings.FilteringEnabled, _settings.IntervalMilliseconds));
        UpdateStatus();
    }

    private void UpdateStatus()
    {
        bool active = _settings.FilteringEnabled && _settings.IntervalMilliseconds > 0;
        StatusText.Text = active
            ? $"Filtering active · {_settings.IntervalMilliseconds} ms"
            : _settings.FilteringEnabled ? "Monitoring only · 0 ms interval" : "Monitoring only · filtering disabled";
        StatusDot.SetResourceReference(Shape.FillProperty, active ? "SuccessInk" : "Muted");
        _tray?.Update(_settings.FilteringEnabled, _started && !_failed);
    }

    private void ThemeClick(object sender, RoutedEventArgs e)
    {
        _settings = _settings with { DarkTheme = !_settings.DarkTheme };
        ThemeManager.Apply(_settings.DarkTheme);
        ThemeManager.ApplyTitleBar(this, _settings.DarkTheme);
        UpdateThemeButton();
        SaveSettings();
    }

    private void UpdateThemeButton()
        => ThemeButton.Content = _settings.DarkTheme ? "Light theme" : "Dark theme";

    private void SettingsClick(object sender, RoutedEventArgs e) => ToggleSettings();

    private void ToggleSettings()
        => SettingsPanel.Visibility = SettingsPanel.Visibility == Visibility.Visible
            ? Visibility.Collapsed : Visibility.Visible;

    private void StartupChanged(object sender, RoutedEventArgs e)
    {
        bool enabled = StartupCheckBox.IsChecked == true;
        try
        {
            WindowsStartup.SetEnabled(enabled);
            ShowNotice(null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException or InvalidOperationException)
        {
            StartupCheckBox.IsChecked = !enabled;
            ShowNotice($"Windows startup could not be changed: {ex.Message}");
        }
    }

    private void WindowBehaviorChanged(object sender, RoutedEventArgs e)
    {
        _settings = _settings with
        {
            CloseToTray = CloseCheckBox.IsChecked == true,
            MinimizeToTray = MinimizeCheckBox.IsChecked == true
        };
        SaveSettings();
    }

    private void SaveSettings() => ShowNotice(SettingsStore.Save(_settings));

    private void ShowNotice(string? message)
    {
        NoticeText.Text = message ?? string.Empty;
        NoticeText.Visibility = string.IsNullOrWhiteSpace(message) ? Visibility.Collapsed : Visibility.Visible;
    }

    private void WindowKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F10 && Keyboard.Modifiers == ModifierKeys.None)
        {
            ToggleSettings();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None && _tray is not null)
        {
            HideToTray();
            e.Handled = true;
        }
    }

    private void HideClick(object sender, RoutedEventArgs e) => HideToTray();

    private void HideToTray()
    {
        if (_tray is not null && !_closed)
            Hide();
    }

    private void RestoreFromTray()
    {
        if (_closed)
            return;

        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;
        Show();
        Activate();
        RefreshStatistics();
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        if (WindowState == WindowState.Minimized && _settings.MinimizeToTray && _tray is not null)
            HideToTray();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_exitRequested && _settings.CloseToTray && _tray is not null)
        {
            e.Cancel = true;
            HideToTray();
        }
        base.OnClosing(e);
    }

    internal void AllowExit() => _exitRequested = true;

    private void ExitApplication()
    {
        if (_closed)
            return;
        AllowExit();
        Close();
    }

    private void RefreshStatistics()
    {
        if (_hook.HasFault && !_failed)
        {
            SetFailure("Keyboard filtering stopped after an internal error. Restart the application to resume.");
            _hook.Dispose();
        }

        if (!IsVisible)
            return;

        var statistics = _debouncer.GetStatistics()
            .OrderByDescending(item => item.SuppressedPresses)
            .ThenBy(item => item.Key.IsVirtualKey)
            .ThenBy(item => item.Key.Code)
            .ThenBy(item => item.Key.IsExtended)
            .ToArray();

        if (_previous.SequenceEqual(statistics))
            return;

        _previous = statistics;
        StatisticsGrid.ItemsSource = statistics.Select(item => new KeyRow(
            KeyboardHook.GetKeyName(item.Key), item.AcceptedPresses, item.SuppressedPresses)).ToArray();

        AcceptedTotal.Text = statistics.Sum(item => item.AcceptedPresses).ToString("N0");
        BlockedTotal.Text = statistics.Sum(item => item.SuppressedPresses).ToString("N0");
        AffectedTotal.Text = statistics.Count(item => item.SuppressedPresses > 0).ToString("N0");
    }

    private void ResetClick(object sender, RoutedEventArgs e)
    {
        _debouncer.ResetStatistics();
        RefreshStatistics();
    }

    private void SetFailure(string message)
    {
        _failed = true;
        EnabledCheckBox.IsChecked = false;
        EnabledCheckBox.IsEnabled = false;
        IntervalBox.IsEnabled = false;
        ApplyButton.IsEnabled = false;
        StatusText.Text = "Keyboard monitor unavailable";
        StatusDot.SetResourceReference(Shape.FillProperty, "DangerInk");
        ShowNotice(message);
        _tray?.Update(false, false);
    }

    protected override void OnClosed(EventArgs e)
    {
        _closed = true;
        _refreshTimer.Stop();
        _hook.Dispose();
        _tray?.Dispose();
        base.OnClosed(e);
    }

    public sealed record KeyRow(string KeyName, long Accepted, long Blocked);
}
