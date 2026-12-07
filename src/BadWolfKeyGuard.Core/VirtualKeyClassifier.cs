namespace BadWolfKeyGuard.Core;

/// <summary>Classifies Windows virtual key codes without changing physical key identity.</summary>
public static class VirtualKeyClassifier
{
    /// <summary>
    /// A-Z, top-row 0-9, and NumPad 0-9 (numeric mode). OEM keys,
    /// modifiers, navigation keys, and NumPad operators use the general interval.
    /// </summary>
    public static bool IsAlphanumeric(uint virtualKey)
        => virtualKey is >= 0x41 and <= 0x5A
            or >= 0x30 and <= 0x39
            or >= 0x60 and <= 0x69;
}
