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
    private readonly KeyboardLayoutSwitcher _layoutSwitcher = new();
    private readonly DispatcherTimer _layoutRefreshTimer;
    private readonly DispatcherTimer _refreshTimer;
    private AppSettings _settings;
    // Protection is enabled at every launch; pausing is session-only.
    private bool _filteringEnabled = true;
    private TrayController? _tray;
    private bool _started;
    private bool _failed;
    private bool _exitRequested;
    private bool _closed;
    private KeyStatistics[] _previous = [];

    public MainWindow()
    {
        _settings = SettingsStore.Load(out var loadError);
        _debouncer = new KeyboardDebouncer(CreateDebounceSettings());
        _hook = new KeyboardHook(_debouncer, _layoutSwitcher.TrySwitch)
        {
            LayoutShortcutCount = _settings.LayoutShortcutCount,
            LayoutShortcutSource = _settings.LayoutShortcutSource
        };

        ThemeManager.Apply(_settings.DarkTheme);
        InitializeComponent();
        SourceInitialized += (_, _) => ThemeManager.ApplyTitleBar(this, _settings.DarkTheme);

        VersionText.Text = $"v{typeof(MainWindow).Assembly.GetName().Version?.ToString(3)}";
        EnabledCheckBox.IsChecked = _filteringEnabled;
        IntervalBox.Text = _settings.IntervalMilliseconds.ToString(CultureInfo.InvariantCulture);
        AlphanumericIntervalBox.Text = _settings.AlphanumericIntervalMilliseconds.ToString(CultureInfo.InvariantCulture);
        CloseCheckBox.IsChecked = _settings.CloseToTray;
        MinimizeCheckBox.IsChecked = _settings.MinimizeToTray;
        LayoutShortcutCountBox.ItemsSource = Enumerable.Range(0, 10).ToArray();
        LayoutShortcutCountBox.SelectedIndex = _settings.LayoutShortcutCount;
        LayoutShortcutCountBox.SelectionChanged += LayoutShortcutCountChanged;
        LayoutShortcutSourceBox.ItemsSource = new[] { "Top row", "NumPad", "Both" };
        LayoutShortcutSourceBox.SelectedIndex = (int)_settings.LayoutShortcutSource;
        LayoutShortcutSourceBox.SelectionChanged += LayoutShortcutSourceChanged;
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
        _layoutRefreshTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(2)
        };
        _layoutRefreshTimer.Tick += (_, _) => RefreshLayoutMapping();
    }

    internal void Start(bool startInTray)
    {
        if (_started || _failed)
            return;

        try
        {
            _tray = new TrayController(Dispatcher, RestoreFromTray, ToggleFromTray, ExitApplication);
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
            RefreshLayoutMapping();
            _hook.Start();
            _started = true;
            UpdateStatus();
            _refreshTimer.Start();
            _layoutRefreshTimer.Start();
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
            SetFiltering(!_filteringEnabled);
    }

    private void SetFiltering(bool enabled)
    {
        if (!_started || _failed)
            return;

        _filteringEnabled = enabled;
        EnabledCheckBox.IsChecked = enabled;
        ApplyFilter();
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

        if (!TryReadInterval(IntervalBox.Text, out int general))
        {
            ShowNotice($"General debounce must be between 0 and {DebounceSettings.MaximumIntervalMilliseconds} ms.");
            IntervalBox.Focus();
            IntervalBox.SelectAll();
            return;
        }

        if (!TryReadInterval(AlphanumericIntervalBox.Text, out int alphanumeric))
        {
            ShowNotice($"Letters, digits, Space, Del and Backspace debounce must be between 0 and {DebounceSettings.MaximumIntervalMilliseconds} ms.");
            AlphanumericIntervalBox.Focus();
            AlphanumericIntervalBox.SelectAll();
            return;
        }

        _settings = _settings with
        {
            IntervalMilliseconds = general,
            AlphanumericIntervalMilliseconds = alphanumeric
        };
        IntervalBox.Text = general.ToString(CultureInfo.InvariantCulture);
        AlphanumericIntervalBox.Text = alphanumeric.ToString(CultureInfo.InvariantCulture);
        ApplyFilter();
        SaveSettings();
    }

    private static bool TryReadInterval(string text, out int interval)
        => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out interval)
            && interval >= 0 && interval <= DebounceSettings.MaximumIntervalMilliseconds;

    private DebounceSettings CreateDebounceSettings()
        => new(_filteringEnabled, _settings.IntervalMilliseconds,
            alphanumericIntervalMilliseconds: _settings.AlphanumericIntervalMilliseconds);

    private void ApplyFilter()
    {
        _debouncer.UpdateSettings(CreateDebounceSettings());
        UpdateStatus();
    }

    private void UpdateStatus()
    {
        bool active = _filteringEnabled &&
            (_settings.IntervalMilliseconds > 0 || _settings.AlphanumericIntervalMilliseconds > 0);
        StatusText.Text = active
            ? "Filtering active"
            : _filteringEnabled ? "Monitoring only · both intervals are 0 ms" : "Monitoring only · filtering disabled";
        StatusDot.SetResourceReference(Shape.FillProperty, active ? "SuccessInk" : "Muted");
        _tray?.Update(_filteringEnabled, _started && !_failed, active);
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
    {
        SettingsPanel.Visibility = SettingsPanel.Visibility == Visibility.Visible
            ? Visibility.Collapsed : Visibility.Visible;
        if (SettingsPanel.Visibility == Visibility.Visible)
            RefreshLayoutMapping();
    }

    private void LayoutShortcutCountChanged(object sender, SelectionChangedEventArgs e)
    {
        if (LayoutShortcutCountBox.SelectedIndex < 0)
            return;

        _settings = _settings with { LayoutShortcutCount = LayoutShortcutCountBox.SelectedIndex };
        _hook.LayoutShortcutCount = _settings.LayoutShortcutCount;
        RefreshLayoutMapping();
        SaveSettings();
    }

    private void LayoutShortcutSourceChanged(object sender, SelectionChangedEventArgs e)
    {
        if (LayoutShortcutSourceBox.SelectedIndex < 0)
            return;

        var source = LayoutShortcutRouter.NormalizeSource((LayoutDigitSource)LayoutShortcutSourceBox.SelectedIndex);
        _settings = _settings with { LayoutShortcutSource = source };
        _hook.LayoutShortcutSource = source;
        SaveSettings();
    }

    private void RefreshLayoutMapping()
    {
        if (_settings.LayoutShortcutCount > 0)
            _layoutSwitcher.Refresh();

        if (!IsVisible && _started)
            return;

        string mapping = _layoutSwitcher.Describe(_settings.LayoutShortcutCount);
        if (LayoutMappingText.Text != mapping)
            LayoutMappingText.Text = mapping;
        LayoutMappingText.ToolTip = mapping;
    }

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
        AlphanumericIntervalBox.IsEnabled = false;
        LayoutShortcutCountBox.IsEnabled = false;
        LayoutShortcutSourceBox.IsEnabled = false;
        ApplyButton.IsEnabled = false;
        StatusText.Text = "Keyboard monitor unavailable";
        StatusDot.SetResourceReference(Shape.FillProperty, "DangerInk");
        ShowNotice(message);
        _tray?.Update(false, false, false);
    }

    protected override void OnClosed(EventArgs e)
    {
        _closed = true;
        _refreshTimer.Stop();
        _layoutRefreshTimer.Stop();
        _hook.Dispose();
        _tray?.Dispose();
        base.OnClosed(e);
    }

    public sealed record KeyRow(string KeyName, long Accepted, long Blocked);
}
