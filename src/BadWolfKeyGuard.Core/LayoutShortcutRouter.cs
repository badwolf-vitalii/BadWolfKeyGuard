namespace BadWolfKeyGuard.Core;

/// <summary>
/// Routes only complete physical top-row digit cycles. A captured cycle stays
/// captured until release, even if modifiers, settings or layouts change.
/// All other events continue through the existing keyboard filter.
/// </summary>
public sealed class LayoutShortcutRouter
{
    private readonly Dictionary<KeyIdentity, bool> _digitCycles = new();
    private readonly HashSet<uint> _initiallyHeld = new();
    private int _count;

    public int Count
    {
        get => _count;
        set => _count = Math.Clamp(value, 0, 9);
    }

    public static bool IsShortcutDigit(uint virtualKey)
        => virtualKey is >= 0x31 and <= 0x39;

    // Called before installing the hook so a digit already held when the
    // application starts cannot be captured in the middle of its press.
    public void MarkInitiallyHeld(uint virtualKey)
    {
        if (IsShortcutDigit(virtualKey))
            _initiallyHeld.Add(virtualKey);
    }

    public bool ShouldSuppress(KeyIdentity key, uint virtualKey, KeyEventKind kind,
        bool winShiftOnly, Func<int, bool> trySwitch)
    {
        if (kind == KeyEventKind.Up)
        {
            _initiallyHeld.Remove(virtualKey);
            return _digitCycles.Remove(key, out bool captured) && captured;
        }

        if (_digitCycles.TryGetValue(key, out bool existing))
            return existing;

        if (!IsShortcutDigit(virtualKey))
            return false;

        int number = (int)(virtualKey - 0x30);
        bool suppress = !_initiallyHeld.Contains(virtualKey)
            && winShiftOnly && number <= Count && trySwitch(number);
        _digitCycles.Add(key, suppress);
        return suppress;
    }
}
