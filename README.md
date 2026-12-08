# BadWolfKeyGuard

A Windows keyboard chatter filtering and keyboard layout switching utility built on .NET 8 and WPF.

**Current version:** 0.3.0

The application monitors physical key presses and optionally suppresses unintended rapid repeat press cycles. The cross-platform Core can be tested independently of the Windows keyboard hook.

## Current implementation

- Per-key debounce state machine: the first press is passed immediately.
- Repeated press cycles within the configured interval after an accepted release are suppressed, including their corresponding releases.
- Typematic repeats of accepted key presses pass without delay.
- Independent physical key identities (scan code and extended-key flag, with virtual-key fallback).
- Configurable general and alphanumeric debounce intervals, global filtering bypass, and aggregate accepted/blocked press counts. The Core also supports per-key intervals; per-key settings are not yet exposed in the desktop UI.
- No recorded input text or sequence of keystrokes.
- Session-wide Windows low-level keyboard hook, with injected input passed through unchanged.
- Compact WPF dashboard with live aggregate key statistics and consistent light and dark themes.
- Shared application icon embedded in the executable and used by the window, taskbar, and notification area.
- Notification area hide/restore controls and optional Windows startup.
- Optional Win+Shift+1–9 keyboard layout switching, with configurable shortcut count and top-row, NumPad or both digit blocks, independent of chatter filtering.
- Persistent debounce intervals, theme, layout shortcut count and digit source, and window behavior settings. Filtering is enabled at every launch.

The default general interval is 50 ms and the default letters/digits interval is 20 ms. The latter applies to Windows virtual keys A–Z, top-row 0–9, NumPad 0–9 in numeric mode, Space, Delete and Backspace; all other keys, including layout-specific OEM keys, use the general interval. Both accept 0–1000 ms, where zero disables suppression for the respective group. Explicit per-key Core overrides take precedence. Settings changes apply at the next press cycle. A blocked cycle remains blocked until its release to prevent unmatched input events.

## Run the application

Open `src/BadWolfKeyGuard.sln` in Visual Studio 2022 and select `BadWolfKeyGuard.Wpf` as the startup project if necessary. Press F5 or Ctrl+F5.

Alternatively, on Windows:

```sh
dotnet run --project src/BadWolfKeyGuard.Wpf/BadWolfKeyGuard.Wpf.csproj
```

Keyboard filtering is enabled at every launch, including Windows startup. You can pause it for the current session from the window or tray menu; the pause does not persist across restarts. Try typing in another application such as Notepad and watch the aggregate counts.

## Desktop controls

- **Keyboard filtering:** enable or disable suppression while aggregate monitoring remains active.
- **Debounce intervals:** set General and Letters, digits, Space, Del, Backspace independently in milliseconds, then choose **Apply** or press Enter in either field. A lower alphanumeric interval allows faster intentional repeated characters and repeated text-editing key presses without changing the general interval.
- **Reset statistics:** clear the current session's aggregate counters.
- **Light theme / Dark theme:** switch the entire window's appearance immediately.
- **Settings (F10):** configure Windows startup, layout shortcuts and the behavior of the minimize and close buttons.
- **Hide to tray (Esc):** hide the window while monitoring continues. Minimize and close also hide the window by default; both behaviors can be disabled independently.
- **Tray icon:** double-click to reopen the window, or use its context menu to open, toggle filtering or exit. **Exit** fully stops monitoring.
- **Start with Windows:** optional, off by default. Registers the current executable in the current user's Windows Run registry key, without administrator rights. Windows launches the application with `--tray`; the window remains hidden unless initialization fails. Disable the option before moving the executable, then re-enable it at its new location.

Settings are saved locally in `%LOCALAPPDATA%/BadWolfKeyGuard/settings.json`. Both intervals, theme, layout shortcut count, digit source and window preferences are restored on launch. Previous settings files without an alphanumeric interval use 20 ms; any legacy saved filtering state is ignored. Statistics are session-only; no input text or sequence of presses is persisted.

## Keyboard layout shortcuts

Open Settings (F10) and select the number of shortcuts to override (0–9). The default is 0, which leaves Windows shortcuts unchanged.

For example, with 4 selected, Win+Shift+1, 2, 3 and 4 request the corresponding numbered input locale. Win+Shift+5–9 and Win+Shift+0 retain their Windows handling. Select **Digit keys** to choose **Top row** (default), **NumPad**, or **Both**. Both blocks map the same digits 1–9 to the same layouts, using the configured count. The choice is saved, and older settings default to Top row. Physical scan codes distinguish keypad digits from the dedicated navigation cluster, even when Shift or NumLock changes the reported virtual key. NumPad shortcuts use the physical digit positions regardless of NumLock. Zero, keypad operators, dedicated navigation keys and combinations with Ctrl or Alt are not captured. Either left or right Win/Shift works. A missing layout or a failed attempt to post the request leaves the shortcut to Windows. The feature remains active in the tray and is independent of the chatter-filtering switch.

The mapping uses loaded Windows input locales, preferring the current user's Keyboard Layout Preload/Substitutes ordering where it can be resolved. Unmatched layouts retain a stable enumeration order during the session. The Settings preview (hover for the full list) shows the actual mapping. Windows does not guarantee that the loaded-locale list exactly matches the Win+Space picker, particularly for IMEs and multiple variants of one language. The cached mapping refreshes every two seconds while shortcuts are enabled and when Settings opens.

The switch posts WM_INPUTLANGCHANGEREQUEST to the focused foreground window; applications can reject the request and elevated/protected windows may prevent it. The application cannot confirm acceptance synchronously. A captured digit's repeats and release are suppressed, without changing the existing debounce state. The shortcut is captured once per press, and a menu-mask event is injected only after a successful request (or if the requested layout is already active).

## Build and tests

Use the .NET 8 SDK or Visual Studio 2022 (17.8 or later).

```sh
dotnet test src/BadWolfKeyGuard.sln --configuration Release
```

## Limitations

Timing-based filtering cannot reliably distinguish chatter from an intentional quick second press. A brief physical release during a held key may interrupt its normal repeat, and a press that begins inside the debounce window stays blocked until release. The algorithm therefore favors paired down/up events over guessing the user's intent.

The Core expects serialized input events and a consistent monotonic millisecond clock. The Windows hook uses Stopwatch and the WPF dispatcher. It does not distinguish separate physical keyboards and ignores injected keyboard events. Hook coverage on secure desktops, elevated applications, games and Raw Input is not guaranteed. Hardware validation, per-key configuration in the UI and automatic chatter detection are still planned.

## License

MIT
