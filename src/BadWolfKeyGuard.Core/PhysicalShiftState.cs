namespace BadWolfKeyGuard.Core;

/// <summary>
/// Tracks the real Shift keys, ignoring compatibility Shift events generated
/// around keypad/navigation input. The OS may temporarily release logical
/// Shift while a physical Shift key is still held.
/// </summary>
public sealed class PhysicalShiftState
{
    private bool _left;
    private bool _right;

    public bool IsDown => _left || _right;

    public void Initialize(bool left, bool right)
    {
        _left = left;
        _right = right;
    }

    public static bool IsSyntheticShift(uint virtualKey, uint scanCode, bool extended)
        => virtualKey is 0x10 or 0xA0 or 0xA1
            && (extended || scanCode > 0xFF);

    public void Observe(uint virtualKey, uint scanCode, bool extended, KeyEventKind kind)
    {
        if (IsSyntheticShift(virtualKey, scanCode, extended))
            return;

        if (virtualKey == 0xA0 || (virtualKey == 0x10 && scanCode == 0x2A))
            _left = kind == KeyEventKind.Down;
        else if (virtualKey == 0xA1 || (virtualKey == 0x10 && scanCode == 0x36))
            _right = kind == KeyEventKind.Down;
    }
}
