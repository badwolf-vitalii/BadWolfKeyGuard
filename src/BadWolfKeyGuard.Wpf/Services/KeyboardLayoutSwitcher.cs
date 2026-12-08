using System.Globalization;
using System.Runtime.InteropServices;
using System.Security;
using BadWolfKeyGuard.Core;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace BadWolfKeyGuard.Wpf.Services;

/// <summary>
/// Caches the loaded input locales outside the low-level hook. Switching
/// posts an asynchronous request to the focused window, without changing
/// the application's own layout or loading new layouts into Windows.
/// </summary>
internal sealed class KeyboardLayoutSwitcher
{
    private const uint WmInputLangChangeRequest = 0x0050;
    private const string PreloadPath = @"Keyboard Layout\Preload";
    private const string SubstitutePath = @"Keyboard Layout\Substitutes";
    private const string LayoutsPath = @"SYSTEM\CurrentControlSet\Control\Keyboard Layouts";
    private LayoutEntry[] _layouts = [];

    public void Refresh()
    {
        try
        {
            var loaded = Forms.InputLanguage.InstalledInputLanguages
                .Cast<Forms.InputLanguage>()
                .Where(language => language.Handle != IntPtr.Zero)
                .Select(language => new LayoutEntry(language.Handle, GetName(language)))
                .GroupBy(entry => entry.Id)
                .Select(group => group.First())
                .ToArray();

            var order = KeyboardLayoutOrder.Arrange(loaded.Select(entry => entry.Id),
                ReadPreferences(), _layouts.Select(entry => entry.Id));
            var byId = loaded.ToDictionary(entry => entry.Id);
            _layouts = order.Select(id => byId[id]).ToArray();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException
            or InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception)
        {
            // An unavailable or transient layout list must not block a Windows shortcut.
            _layouts = [];
        }
    }

    public string Describe(int count)
    {
        if (count == 0)
            return "Disabled. Windows handles all Win+Shift+number shortcuts.";

        if (_layouts.Length == 0)
            return "No keyboard layouts available. Windows shortcuts are unchanged.";

        var entries = _layouts.Take(count).Select((entry, index) => $"{index + 1}: {entry.Name}");
        string result = string.Join("  |  ", entries);
        if (count > _layouts.Length)
            result += $"  |  {_layouts.Length + 1}–{count}: Windows default";
        return result;
    }

    public bool TrySwitch(int number)
    {
        if (number < 1 || number > _layouts.Length)
            return false;

        var target = _layouts[number - 1].Handle;
        var info = new GuiThreadInfo { Size = (uint)Marshal.SizeOf<GuiThreadInfo>() };
        if (!GetGUIThreadInfo(0, ref info))
            return false;

        IntPtr window = info.Focus != IntPtr.Zero ? info.Focus : info.Active;
        if (window == IntPtr.Zero)
            return false;

        uint thread = GetWindowThreadProcessId(window, IntPtr.Zero);
        if (thread == 0)
            return false;

        // A request for the already active layout is still a valid shortcut.
        if (GetKeyboardLayout(thread) != target &&
            !PostMessage(window, WmInputLangChangeRequest, IntPtr.Zero, target))
            return false;

        // The shell did not see the captured digit. Mask Win's menu activation
        // using an unassigned virtual key, without releasing real modifiers.
        // Our hook deliberately passes injected events through unchanged.
        MaskStartMenu();
        return true;
    }

    private static LayoutPreference[] ReadPreferences()
    {
        try
        {
            using var preload = Registry.CurrentUser.OpenSubKey(PreloadPath);
            using var substitutes = Registry.CurrentUser.OpenSubKey(SubstitutePath);
            if (preload is null)
                return [];

            var orderedNames = preload.GetValueNames()
                .Select(name => (Name: name, Valid: int.TryParse(name, NumberStyles.None,
                    CultureInfo.InvariantCulture, out int index), Index: index))
                .Where(item => item.Valid && item.Index > 0)
                .OrderBy(item => item.Index);

            var result = new List<LayoutPreference>();
            foreach (var item in orderedNames)
            {
                if (preload.GetValue(item.Name) is not string original ||
                    !uint.TryParse(original, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint originalId))
                    continue;

                string effective = substitutes?.GetValue(original) as string ?? original;
                if (!uint.TryParse(effective, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint layoutId))
                    continue;

                ushort? device = null;
                if ((layoutId >> 16) == 0)
                    device = (ushort)layoutId;
                else
                {
                    using var layoutKey = Registry.LocalMachine.OpenSubKey(LayoutsPath + "\\" + effective);
                    if (layoutKey?.GetValue("Layout Id") is string special &&
                        ushort.TryParse(special, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ushort id) &&
                        id <= 0x0FFF)
                        device = (ushort)(0xF000 | id);
                }

                result.Add(new LayoutPreference((ushort)originalId, device));
            }

            return result.ToArray();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException
            or ArgumentException)
        {
            return [];
        }
    }

    private static string GetName(Forms.InputLanguage language)
    {
        try
        {
            string culture = language.Culture.DisplayName;
            string name = language.LayoutName;
            return string.IsNullOrWhiteSpace(name) ? culture : $"{culture} / {name}";
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException
            or IOException or UnauthorizedAccessException or SecurityException)
        {
            return $"HKL {unchecked((uint)language.Handle.ToInt64()):X8}";
        }
    }

    private static void MaskStartMenu()
    {
        const ushort unassignedVirtualKey = 0xE8;
        var inputs = new[]
        {
            new NativeInput { Type = 1, Data = new InputUnion
                { Keyboard = new KeyboardInput { VirtualKey = unassignedVirtualKey } } },
            new NativeInput { Type = 1, Data = new InputUnion
                { Keyboard = new KeyboardInput { VirtualKey = unassignedVirtualKey, Flags = 2 } } }
        };
        _ = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<NativeInput>());
    }

    private sealed record LayoutEntry(IntPtr Handle, string Name)
    {
        public uint Id => unchecked((uint)Handle.ToInt64());
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GuiThreadInfo
    {
        public uint Size;
        public uint Flags;
        public IntPtr Active;
        public IntPtr Focus;
        public IntPtr Capture;
        public IntPtr MenuOwner;
        public IntPtr MoveSize;
        public IntPtr Caret;
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeInput
    {
        public uint Type;
        public InputUnion Data;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public KeyboardInput Keyboard;
        // The union must also be large enough for MOUSEINPUT (x86 and x64).
        [FieldOffset(0)] public MouseInput Mouse;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        public ushort VirtualKey, Scan;
        public uint Flags, Time;
        public UIntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        public int X, Y;
        public uint MouseData, Flags, Time;
        public UIntPtr ExtraInfo;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetGUIThreadInfo(uint threadId, ref GuiThreadInfo info);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, IntPtr processId);

    [DllImport("user32.dll")]
    private static extern IntPtr GetKeyboardLayout(uint threadId);

    [DllImport("user32.dll", EntryPoint = "PostMessageW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, [In] NativeInput[] inputs, int inputSize);
}
