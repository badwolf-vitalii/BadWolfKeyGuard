using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Input;
using BadWolfKeyGuard.Core;

namespace BadWolfKeyGuard.Wpf;

/// <summary>Session-wide low-level keyboard filter, owned by the WPF dispatcher thread.</summary>
internal sealed class KeyboardHook : IDisposable
{
    private const int WhKeyboardLl = 13;
    private const uint WmKeyDown = 0x0100;
    private const uint WmKeyUp = 0x0101;
    private const uint WmSysKeyDown = 0x0104;
    private const uint WmSysKeyUp = 0x0105;
    private const uint LlkhfExtended = 0x01;
    private const uint LlkhfLowerIlInjected = 0x02;
    private const uint LlkhfInjected = 0x10;

    private readonly KeyboardDebouncer _debouncer;
    private readonly LayoutShortcutRouter _layoutShortcuts = new();
    private readonly PhysicalShiftState _physicalShift = new();
    private readonly Func<int, bool> _trySwitchLayout;
    private readonly HookProc _callback;
    private readonly long _clockStart = Stopwatch.GetTimestamp();
    private IntPtr _handle;

    public KeyboardHook(KeyboardDebouncer debouncer, Func<int, bool> trySwitchLayout)
    {
        _debouncer = debouncer;
        _trySwitchLayout = trySwitchLayout;
        _callback = OnKeyboardEvent;
    }

    public bool HasFault { get; private set; }

    public int LayoutShortcutCount
    {
        get => _layoutShortcuts.Count;
        set => _layoutShortcuts.Count = value;
    }

    public LayoutDigitSource LayoutShortcutSource
    {
        get => _layoutShortcuts.Source;
        set => _layoutShortcuts.Source = value;
    }

    public void Start()
    {
        if (_handle != IntPtr.Zero)
            return;

        IntPtr module = GetModuleHandle(null);
        if (module == IntPtr.Zero)
            throw new Win32Exception(Marshal.GetLastWin32Error());

        _physicalShift.Initialize(IsDown(0xA0), IsDown(0xA1));
        for (uint digit = 1; digit <= 9; digit++)
        {
            if (IsDown(0x30 + digit))
                _layoutShortcuts.MarkInitiallyHeld(0x30 + digit);
            if (IsDown(0x60 + digit))
                _layoutShortcuts.MarkInitiallyHeld(0x60 + digit);
        }

        // If a navigation-form keypad key was already held before startup,
        // its physical origin is unknown. Conservatively allow that slot's
        // first cycle to pass. Dedicated navigation keys remain untouched.
        uint[] keypadNavigation = [0x23, 0x28, 0x22, 0x25, 0x0C, 0x27, 0x24, 0x26, 0x21];
        for (int i = 0; i < keypadNavigation.Length; i++)
            if (IsDown(keypadNavigation[i]))
                _layoutShortcuts.MarkInitiallyHeld((uint)(0x61 + i));

        _handle = SetWindowsHookEx(WhKeyboardLl, _callback, module, 0);
        if (_handle == IntPtr.Zero)
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    private IntPtr OnKeyboardEvent(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0 && !HasFault)
        {
            try
            {
                var message = unchecked((uint)wParam.ToInt64());
                if (message is WmKeyDown or WmKeyUp or WmSysKeyDown or WmSysKeyUp)
                {
                    var data = Marshal.PtrToStructure<KeyboardData>(lParam);

                    // Preserve software-generated input. Only physical events are counted.
                    if ((data.Flags & (LlkhfInjected | LlkhfLowerIlInjected)) == 0)
                    {
                        bool extended = (data.Flags & LlkhfExtended) != 0;
                        var key = KeyIdentity.FromKeyboardEvent(data.VirtualKey, data.ScanCode, extended);

                        var kind = message is WmKeyDown or WmSysKeyDown
                            ? KeyEventKind.Down
                            : KeyEventKind.Up;

                        // Leave Windows' synthetic Shift compatibility events alone;
                        // they must not reset physical Shift state or enter debounce.
                        if (PhysicalShiftState.IsSyntheticShift(data.VirtualKey, data.ScanCode, extended))
                            return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);

                        _physicalShift.Observe(data.VirtualKey, data.ScanCode, extended, kind);
                        bool winShiftOnly = kind == KeyEventKind.Down && LayoutShortcutRouter.IsShortcutDigit(key, data.VirtualKey)
                            && _layoutShortcuts.Count > 0 && IsWinShiftOnly();
                        if (_layoutShortcuts.ShouldSuppress(key, data.VirtualKey, kind, winShiftOnly, _trySwitchLayout))
                            return new IntPtr(1);

                        long now = (long)Stopwatch.GetElapsedTime(_clockStart).TotalMilliseconds;

                        if (_debouncer.Process(key, kind, now,
                                VirtualKeyClassifier.IsAlphanumeric(data.VirtualKey)) == FilterDecision.Suppress)
                            return new IntPtr(1);
                    }
                }
            }
            catch (Exception)
            {
                // A hook must never propagate a managed exception into Windows.
                // Fail open and report the fault on the next UI refresh.
                HasFault = true;
            }
        }

        return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
    }

    private bool IsWinShiftOnly()
        => (IsDown(0x5B) || IsDown(0x5C)) // left/right Win
            && _physicalShift.IsDown // unaffected by keypad compatibility Shift releases
            && !IsDown(0xA2) && !IsDown(0xA3) // Ctrl
            && !IsDown(0xA4) && !IsDown(0xA5); // Alt

    private static bool IsDown(uint virtualKey) => (GetAsyncKeyState((int)virtualKey) & 0x8000) != 0;

    public void Dispose()
    {
        if (_handle != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_handle);
            _handle = IntPtr.Zero;
        }

        GC.KeepAlive(_callback);
    }

    public static string GetKeyName(KeyIdentity key)
    {
        if (key.IsVirtualKey)
        {
            var name = KeyInterop.KeyFromVirtualKey(unchecked((int)key.Code));
            return name == Key.None ? $"VK 0x{key.Code:X2}" : name.ToString();
        }

        int lParam = unchecked((int)((key.Code & 0xFF) << 16));
        if (key.IsExtended)
            lParam |= 1 << 24;

        var buffer = new StringBuilder(128);
        return GetKeyNameText(lParam, buffer, buffer.Capacity) > 0
            ? buffer.ToString()
            : $"Scan 0x{key.Code:X2}" + (key.IsExtended ? " (extended)" : "");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardData
    {
        public uint VirtualKey;
        public uint ScanCode;
        public uint Flags;
        public uint Time;
        public UIntPtr ExtraInfo;
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", EntryPoint = "SetWindowsHookExW", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, HookProc callback,
        IntPtr module, uint threadId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hook);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKey);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hook, int code,
        IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW",
        CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? name);

    [DllImport("user32.dll", EntryPoint = "GetKeyNameTextW", CharSet = CharSet.Unicode)]
    private static extern int GetKeyNameText(int lParam, StringBuilder buffer, int size);
}
