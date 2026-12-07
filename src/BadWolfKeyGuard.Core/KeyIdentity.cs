namespace BadWolfKeyGuard.Core;

/// <summary>
/// Identifies a physical key by scan code and the extended-key flag.
/// A virtual-key code is used only when no scan code is available.
/// </summary>
public readonly record struct KeyIdentity(uint Code, bool IsExtended, bool IsVirtualKey)
{
    public static KeyIdentity FromKeyboardEvent(uint virtualKey, uint scanCode, bool isExtended)
        => scanCode != 0
            ? new KeyIdentity(scanCode, isExtended, false)
            : new KeyIdentity(virtualKey, isExtended, true);
}

public enum KeyEventKind
{
    Down,
    Up
}

public enum FilterDecision
{
    Pass,
    Suppress
}

/// <summary>Aggregated counts; typematic repeats are not new presses.</summary>
public readonly record struct KeyStatistics(
    KeyIdentity Key,
    long AcceptedPresses,
    long SuppressedPresses);
