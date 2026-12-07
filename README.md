# BadWolfKeyGuard

A Windows keyboard chatter filtering utility built on .NET 8 and WPF.

**Current version:** 0.1.0

The application monitors physical key presses and optionally suppresses unintended rapid repeat press cycles. The cross-platform Core can be tested independently of the Windows keyboard hook.

## Current implementation

- Per-key debounce state machine: the first press is passed immediately.
- Repeated press cycles within the configured interval after an accepted release are suppressed, including their corresponding releases.
- Typematic repeats of accepted key presses pass without delay.
- Independent physical key identities (scan code and extended-key flag, with virtual-key fallback).
- Configurable global debounce interval, global filtering bypass, and aggregate accepted/blocked press counts. The Core also supports per-key intervals; per-key settings are not yet exposed in the desktop UI.
- No recorded input text or sequence of keystrokes.
- Session-wide Windows low-level keyboard hook, with injected input passed through unchanged.
- Compact WPF dashboard with live aggregate key statistics and consistent light and dark themes.
- Shared application icon embedded in the executable and used by the window, taskbar, and notification area.
- Notification area hide/restore controls and optional Windows startup.
- Persistent filtering, interval, theme, and window behavior settings.

The default interval is 50 ms; configurable intervals are 0–1000 ms, where zero disables suppression. Settings changes apply at the next press cycle. A blocked cycle remains blocked until its release to prevent unmatched input events.

## Run the application

Open `src/BadWolfKeyGuard.sln` in Visual Studio 2022 and select `BadWolfKeyGuard.Wpf` as the startup project if necessary. Press F5 or Ctrl+F5.

Alternatively, on Windows:

```sh
dotnet run --project src/BadWolfKeyGuard.Wpf/BadWolfKeyGuard.Wpf.csproj
```

On the first launch, filtering is off and the interval is 50 ms. Enable **Keyboard filtering** to begin blocking chatter. Try typing in another application such as Notepad and watch the aggregate counts.

## Desktop controls

- **Keyboard filtering:** enable or disable suppression while aggregate monitoring remains active.
- **Debounce interval:** enter an interval in milliseconds, then choose **Apply** or press Enter.
- **Reset statistics:** clear the current session's aggregate counters.
- **Light theme / Dark theme:** switch the entire window's appearance immediately.
- **Settings (F10):** configure Windows startup and the behavior of the minimize and close buttons.
- **Hide to tray (Esc):** hide the window while monitoring continues. Minimize and close also hide the window by default; both behaviors can be disabled independently.
- **Tray icon:** double-click to reopen the window, or use its context menu to open, toggle filtering or exit. **Exit** fully stops monitoring.
- **Start with Windows:** optional, off by default. Registers the current executable in the current user's Windows Run registry key, without administrator rights. Windows launches the application with `--tray`; the window remains hidden unless initialization fails. Disable the option before moving the executable, then re-enable it at its new location.

Settings are saved locally in `%LOCALAPPDATA%/BadWolfKeyGuard/settings.json`. The current filtering state, interval, theme and window preferences are restored on launch. Statistics are session-only; no input text or sequence of presses is persisted.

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
