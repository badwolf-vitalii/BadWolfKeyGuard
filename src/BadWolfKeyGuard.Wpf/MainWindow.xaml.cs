using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using BadWolfKeyGuard.Core;

namespace BadWolfKeyGuard.Wpf;

public partial class MainWindow : Window
{
    private readonly KeyboardDebouncer _debouncer = new(new DebounceSettings(enabled: false));
    private readonly KeyboardHook _hook;
    private readonly DispatcherTimer _refreshTimer;
    private int _interval = DebounceSettings.DefaultIntervalMilliseconds;
    private bool _started;
    private bool _failed;
    private KeyStatistics[] _previous = [];

    public MainWindow()
    {
        InitializeComponent();
        _hook = new KeyboardHook(_debouncer);
        _refreshTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(500)
        };
        _refreshTimer.Tick += (_, _) => RefreshStatistics();
        VersionText.Text = $"v{typeof(MainWindow).Assembly.GetName().Version?.ToString(3)}";
        IntervalBox.Text = _interval.ToString(CultureInfo.InvariantCulture);
        TotalsText.Text = "Accepted: 0    Blocked: 0";
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_started || _failed)
            return;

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
    }

    private void FilterChanged(object sender, RoutedEventArgs e)
    {
        ApplySettings();
    }

    private void ApplyClick(object sender, RoutedEventArgs e)
    {
        ApplySettings();
    }

    private void IntervalKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            ApplySettings();
            e.Handled = true;
        }
    }

    private void ApplySettings()
    {
        if (!_started || _failed)
            return;

        if (!int.TryParse(IntervalBox.Text, NumberStyles.Integer,
                CultureInfo.InvariantCulture, out var value) ||
            value < 0 || value > DebounceSettings.MaximumIntervalMilliseconds)
        {
            // Toggling protection must still work even if an unfinished edit is invalid.
            _debouncer.UpdateSettings(new DebounceSettings(EnabledCheckBox.IsChecked == true, _interval));
            StatusText.Text = $"Enter an interval from 0 to {DebounceSettings.MaximumIntervalMilliseconds} ms. Current interval: {_interval} ms.";
            return;
        }

        _interval = value;
        IntervalBox.Text = _interval.ToString(CultureInfo.InvariantCulture);
        _debouncer.UpdateSettings(new DebounceSettings(EnabledCheckBox.IsChecked == true, _interval));
        UpdateStatus();
    }

    private void UpdateStatus()
    {
        StatusText.Text = EnabledCheckBox.IsChecked == true && _interval > 0
            ? $"Filtering enabled: {_interval} ms. Changes apply to the next press cycle."
            : "Monitoring only. No new key presses will be blocked.";
    }

    private void RefreshStatistics()
    {
        if (_hook.HasFault && !_failed)
        {
            SetFailure("Keyboard filtering stopped after an internal error. Restart the application to resume.");
            _hook.Dispose();
        }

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

        TotalsText.Text = $"Accepted: {statistics.Sum(item => item.AcceptedPresses):N0}    Blocked: {statistics.Sum(item => item.SuppressedPresses):N0}";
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
        StatusText.Text = message;
    }

    protected override void OnClosed(EventArgs e)
    {
        _refreshTimer.Stop();
        _hook.Dispose();
        base.OnClosed(e);
    }

    public sealed record KeyRow(string KeyName, long Accepted, long Blocked);
}
