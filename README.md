# BadWolfKeyGuard

A Windows keyboard chatter filtering utility in development, built on .NET 8.
The WPF application is executable on Windows; the Core is independent of Windows and can be tested without a keyboard hook.

## Current implementation

- Per-key debounce state machine: the first press is passed immediately.
- Repeated press cycles within the configured interval after an accepted release are suppressed, including their corresponding releases.
- Typematic repeats of accepted key presses pass without delay.
- Independent physical key identities (scan code and extended-key flag, with virtual-key fallback).
- Global and per-key intervals, a global bypass, and aggregate accepted/suppressed press counts.
- No recorded input text or sequence of keystrokes.
- Session-wide Windows low-level keyboard hook, with injected input passed through unchanged.
- WPF window with an enable switch, adjustable global interval, and live aggregate key statistics.

The default interval is 50 ms; configurable intervals are 0–1000 ms, where zero disables suppression. Settings changes apply at the next press cycle. A blocked cycle remains blocked until its release to prevent unmatched input events.

## Run the application

Open `src/BadWolfKeyGuard.sln` in Visual Studio 2022 and select `BadWolfKeyGuard.Wpf` as the startup project if necessary. Press F5 or Ctrl+F5.

Alternatively, on Windows:

```sh
dotnet run --project src/BadWolfKeyGuard.Wpf/BadWolfKeyGuard.Wpf.csproj
```

The app starts in monitoring-only mode. Select **Enable keyboard filtering** to begin filtering; the initial interval is 50 ms. Try typing in another application such as Notepad and watch the aggregate counts. Minimize the window to keep the hook active; close it to stop. Settings and counters are temporary in this initial version.

## Build and tests

Use the .NET 8 SDK or Visual Studio 2022 (17.8 or later).

```sh
dotnet test src/BadWolfKeyGuard.sln --configuration Release
```

## Limitations

Timing-based filtering cannot reliably distinguish chatter from an intentional quick second press. A brief physical release during a held key may interrupt its normal repeat, and a press that begins inside the debounce window stays blocked until release. The algorithm therefore favors paired down/up events over guessing the user's intent.

The Core expects serialized input events and a consistent monotonic millisecond clock. The Windows hook uses Stopwatch and the WPF dispatcher. It does not distinguish separate physical keyboards and ignores injected keyboard events. Hook coverage on secure desktops, elevated applications, games and Raw Input is not guaranteed. Hardware validation, persistent settings, per-key configuration in the UI, automatic chatter detection, themes, tray and startup support are still planned.

## License

MIT
