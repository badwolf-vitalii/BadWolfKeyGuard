using System.Collections.ObjectModel;

namespace BadWolfKeyGuard.Core;

/// <summary>Immutable filter configuration, safe to replace between events.</summary>
public sealed class DebounceSettings
{
    public const int DefaultIntervalMilliseconds = 50;
    public const int DefaultAlphanumericIntervalMilliseconds = 20;
    public const int MaximumIntervalMilliseconds = 1000;

    public DebounceSettings(
        bool enabled = true,
        int intervalMilliseconds = DefaultIntervalMilliseconds,
        IReadOnlyDictionary<KeyIdentity, int>? perKeyIntervals = null,
        int alphanumericIntervalMilliseconds = DefaultAlphanumericIntervalMilliseconds)
    {
        ValidateInterval(intervalMilliseconds);
        ValidateInterval(alphanumericIntervalMilliseconds);
        Enabled = enabled;
        IntervalMilliseconds = intervalMilliseconds;
        AlphanumericIntervalMilliseconds = alphanumericIntervalMilliseconds;

        var copy = new Dictionary<KeyIdentity, int>();
        if (perKeyIntervals is not null)
        {
            foreach (var (key, interval) in perKeyIntervals)
            {
                ValidateInterval(interval);
                copy.Add(key, interval);
            }
        }

        PerKeyIntervals = new ReadOnlyDictionary<KeyIdentity, int>(copy);
    }

    public bool Enabled { get; }
    public int IntervalMilliseconds { get; }
    public int AlphanumericIntervalMilliseconds { get; }
    public IReadOnlyDictionary<KeyIdentity, int> PerKeyIntervals { get; }

    /// <summary>A zero interval disables filtering for the corresponding key.</summary>
    public int GetIntervalMilliseconds(KeyIdentity key, bool isAlphanumeric = false)
        => !Enabled ? 0
            : PerKeyIntervals.TryGetValue(key, out var interval)
                ? interval
                : isAlphanumeric ? AlphanumericIntervalMilliseconds : IntervalMilliseconds;

    private static void ValidateInterval(int interval)
    {
        if (interval is < 0 or > MaximumIntervalMilliseconds)
            throw new ArgumentOutOfRangeException(nameof(interval), interval,
                $"Expected an interval between 0 and {MaximumIntervalMilliseconds} ms.");
    }
}
