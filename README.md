# BadWolfKeyGuard

A Windows keyboard chatter filtering utility in development, built on .NET 8.
The initial Core is independent of Windows and can be tested without a keyboard hook.

## Current implementation

- Per-key debounce state machine: the first press is passed immediately.
- Repeated press cycles within the configured interval after an accepted release are suppressed, including their corresponding releases.
- Typematic repeats of accepted key presses pass without delay.
- Independent physical key identities (scan code and extended-key flag, with virtual-key fallback).
- Global and per-key intervals, a global bypass, and aggregate accepted/suppressed press counts.
- No recorded input text or sequence of keystrokes.

The default interval is 50 ms; configurable intervals are 0–1000 ms, where zero disables suppression. Settings changes apply at the next press cycle. A blocked cycle remains blocked until its release to prevent unmatched input events.

## Build and tests

Use the .NET 8 SDK or Visual Studio 2022 (17.8 or later).

```sh
dotnet test src/BadWolfKeyGuard.sln --configuration Release
```

## Limitations

Timing-based filtering cannot reliably distinguish chatter from an intentional quick second press. A brief physical release during a held key may interrupt its normal repeat, and a press that begins inside the debounce window stays blocked until release. The algorithm therefore favors paired down/up events over guessing the user's intent.

The Core expects serialized input events and a consistent monotonic millisecond clock (for example, Environment.TickCount64). It does not install a global hook or distinguish separate physical keyboards. The Windows integration, real hardware validation, WPF UI, diagnostics, tray and startup support are planned; this is not yet a usable desktop application.

## License

MIT
