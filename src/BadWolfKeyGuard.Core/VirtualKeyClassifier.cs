namespace BadWolfKeyGuard.Core;

/// <summary>Classifies Windows virtual key codes without changing physical key identity.</summary>
public static class VirtualKeyClassifier
{
    /// <summary>
    /// Keys using the alphanumeric debounce interval: A-Z, top-row 0-9,
    /// NumPad 0-9 (numeric mode), Space, Delete and Backspace. Other keys use the general interval.
    /// </summary>
    public static bool IsAlphanumeric(uint virtualKey)
        => virtualKey is >= 0x41 and <= 0x5A
            or >= 0x30 and <= 0x39
            or >= 0x60 and <= 0x69
            or 0x20 // VK_SPACE
            or 0x2E // VK_DELETE
            or 0x08; // VK_BACK
}
