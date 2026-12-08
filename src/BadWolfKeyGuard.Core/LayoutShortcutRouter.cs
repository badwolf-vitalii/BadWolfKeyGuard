namespace BadWolfKeyGuard.Core;

public enum LayoutDigitSource
{
    TopRow = 0,
    NumPad = 1,
    Both = 2
}

/// <summary>
/// Routes complete physical digit cycles from the selected keyboard block.
/// A captured cycle stays captured until release, even if modifiers, settings,
/// virtual key codes or layouts change.
/// </summary>
public sealed class LayoutShortcutRouter
{
    private readonly Dictionary<KeyIdentity, bool> _digitCycles = new();
    private readonly HashSet<(LayoutDigitSource Source, int Number)> _initiallyHeld = new();
    private int _count;
    private LayoutDigitSource _source;

    public int Count
    {
        get => _count;
        set => _count = Math.Clamp(value, 0, 9);
    }

    public LayoutDigitSource Source
    {
        get => _source;
        set => _source = NormalizeSource(value);
    }

    public static LayoutDigitSource NormalizeSource(LayoutDigitSource source)
        => source is LayoutDigitSource.TopRow or LayoutDigitSource.NumPad or LayoutDigitSource.Both
            ? source : LayoutDigitSource.TopRow;

    public static bool IsShortcutDigit(KeyIdentity key, uint virtualKey)
        => TryGetDigit(key, virtualKey, out _, out _);

    // Called before installing the hook for digits already down at startup.
    // Store the digit's physical block rather than its changing virtual key.
    public void MarkInitiallyHeld(uint virtualKey)
    {
        var key = KeyIdentity.FromKeyboardEvent(virtualKey, 0, false);
        if (TryGetDigit(key, virtualKey, out var source, out int number))
            _initiallyHeld.Add((source, number));
    }

    public bool ShouldSuppress(KeyIdentity key, uint virtualKey, KeyEventKind kind,
        bool winShiftOnly, Func<int, bool> trySwitch)
    {
        bool isDigit = TryGetDigit(key, virtualKey, out var source, out int number);
        if (kind == KeyEventKind.Up)
        {
            if (isDigit)
                _initiallyHeld.Remove((source, number));
            return _digitCycles.Remove(key, out bool captured) && captured;
        }

        if (_digitCycles.TryGetValue(key, out bool existing))
            return existing;

        if (!isDigit)
            return false;

        bool suppress = !_initiallyHeld.Contains((source, number))
            && (Source == LayoutDigitSource.Both || Source == source)
            && winShiftOnly && number <= Count && trySwitch(number);

        // Also remember pass-through cycles, so changing the source or
        // pressing modifiers during a held digit cannot capture its repeat.
        _digitCycles.Add(key, suppress);
        return suppress;
    }

    private static bool TryGetDigit(KeyIdentity key, uint virtualKey,
        out LayoutDigitSource source, out int number)
    {
        source = LayoutDigitSource.TopRow;
        number = 0;
        if (key.IsExtended)
            return false;

        if (key.IsVirtualKey)
        {
            // With no scan code, never interpret navigation keys as NumPad.
            if (virtualKey is >= 0x31 and <= 0x39)
                number = (int)(virtualKey - 0x30);
            else if (virtualKey is >= 0x61 and <= 0x69)
            {
                source = LayoutDigitSource.NumPad;
                number = (int)(virtualKey - 0x60);
            }
            return number != 0;
        }

        if (key.Code is >= 0x02 and <= 0x0A)
        {
            number = (int)key.Code - 1;
            return true;
        }

        // Shift/NumLock can change VK_NUMPADn into Home, End, arrows, etc.
        // The non-extended physical scan code still identifies the digit.
        // The dedicated navigation cluster has the extended flag and is excluded.
        source = LayoutDigitSource.NumPad;
        number = key.Code switch
        {
            0x4F => 1,
            0x50 => 2,
            0x51 => 3,
            0x4B => 4,
            0x4C => 5,
            0x4D => 6,
            0x47 => 7,
            0x48 => 8,
            0x49 => 9,
            _ => 0
        };
        return number != 0;
    }
}
