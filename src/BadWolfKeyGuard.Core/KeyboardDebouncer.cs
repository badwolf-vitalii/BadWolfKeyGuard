namespace BadWolfKeyGuard.Core;

/// <summary>
/// Immediate, release-based debounce. All methods must be called serially
/// on the input owner's thread. No timers, I/O, or Windows dependencies.
/// </summary>
public sealed class KeyboardDebouncer
{
    private readonly Dictionary<KeyIdentity, KeyState> _keys = new();
    private DebounceSettings _settings;

    public KeyboardDebouncer(DebounceSettings? settings = null)
        => _settings = settings ?? new DebounceSettings();

    /// <summary>
    /// Settings affect new press cycles. An already accepted or suppressed
    /// cycle keeps its decision until its corresponding KeyUp.
    /// </summary>
    public void UpdateSettings(DebounceSettings settings)
        => _settings = settings ?? throw new ArgumentNullException(nameof(settings));

    /// <param name="key">Physical key identity.</param>
    /// <param name="kind">Down (including typematic repeats) or Up.</param>
    /// <param name="timestampMilliseconds">
    /// Monotonic millisecond timestamp, e.g. Environment.TickCount64.
    /// Use the same time source for all events.
    /// </param>
    /// <param name="isAlphanumeric">Whether this event's virtual key belongs to the letter/digit group. Only used for a new down cycle.</param>
    public FilterDecision Process(KeyIdentity key, KeyEventKind kind, long timestampMilliseconds,
        bool isAlphanumeric = false)
    {
        if (kind == KeyEventKind.Up)
            return Release(key, timestampMilliseconds);

        if (kind != KeyEventKind.Down)
            throw new ArgumentOutOfRangeException(nameof(kind));

        if (!_keys.TryGetValue(key, out var state))
        {
            state = new KeyState();
            _keys.Add(key, state);
        }

        // A down while already held is typematic (or another duplicate
        // down without a release). Keep the current cycle's decision.
        if (state.Phase == PressPhase.Accepted)
            return FilterDecision.Pass;
        if (state.Phase == PressPhase.Suppressed)
            return FilterDecision.Suppress;

        var interval = _settings.GetIntervalMilliseconds(key, isAlphanumeric);
        if (interval > 0 &&
            state.LastAcceptedRelease is long releasedAt &&
            timestampMilliseconds >= releasedAt &&
            timestampMilliseconds - releasedAt < interval)
        {
            state.Phase = PressPhase.Suppressed;
            state.SuppressedPresses++;
            return FilterDecision.Suppress;
        }

        state.Phase = PressPhase.Accepted;
        state.AcceptedPresses++;
        return FilterDecision.Pass;
    }

    /// <summary>Returns a detached snapshot of aggregate counts only.</summary>
    public KeyStatistics[] GetStatistics()
        => _keys
            .Where(pair => pair.Value.AcceptedPresses != 0 || pair.Value.SuppressedPresses != 0)
            .Select(pair => new KeyStatistics(pair.Key,
                pair.Value.AcceptedPresses, pair.Value.SuppressedPresses))
            .ToArray();

    /// <summary>Clears counters without changing active key cycles or debounce history.</summary>
    public void ResetStatistics()
    {
        foreach (var state in _keys.Values)
        {
            state.AcceptedPresses = 0;
            state.SuppressedPresses = 0;
        }
    }

    private FilterDecision Release(KeyIdentity key, long timestampMilliseconds)
    {
        // Fail open for an unmatched release (e.g. monitoring started
        // while the key was already held).
        if (!_keys.TryGetValue(key, out var state) || state.Phase == PressPhase.Idle)
            return FilterDecision.Pass;

        var wasSuppressed = state.Phase == PressPhase.Suppressed;
        state.Phase = PressPhase.Idle;

        if (wasSuppressed)
            return FilterDecision.Suppress;

        // Only a release actually delivered to the application starts
        // the next debounce window. Chatter cannot extend it indefinitely.
        state.LastAcceptedRelease = timestampMilliseconds;
        return FilterDecision.Pass;
    }

    private enum PressPhase
    {
        Idle,
        Accepted,
        Suppressed
    }

    private sealed class KeyState
    {
        public PressPhase Phase;
        public long? LastAcceptedRelease;
        public long AcceptedPresses;
        public long SuppressedPresses;
    }
}
