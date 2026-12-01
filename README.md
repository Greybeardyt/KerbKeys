# KerbKeys

Windows tray hotkey manager. Bind a global hotkey to launch or focus an app, run an exe, type text, send keys, or run a short macro. One pause key unregisters every binding. The editor uses a KSP2-style pixel chrome.

This slice covers design milestones **M0–M2** plus a usable binding editor (part of **M4**). Grok Bot mic automation is wired in config and `uiaClick` is implemented, but the real window/button names are still placeholders until they are confirmed on the target machine.

Windows only. No admin rights. No database. Config is JSON in `%APPDATA%\KerbKeys\config.json`.

## Requirements

- Windows 10/11
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) to build
- Runtime: self-contained publish does not need a machine-wide SDK

## Run from source

```powershell
dotnet restore
dotnet run --project src/KerbKeys.App
```

The app lives in the tray. First launch opens the editor. Later launches stay in the tray; double-click the icon (or Open) to show the window. Closing the window hides it; **Quit** from the tray exits.

Default bindings (edit or disable anything that collides):

| Hotkey | Action |
|---|---|
| `ctrl+alt+g` | Focus/launch Grok Bot, then UIA-click Microphone |
| `ctrl+alt+n` | Toggle Notepad |
| `win+alt+t` | Toggle Windows Terminal |
| `ctrl+alt+s` | Type an email signature |
| `ctrl+alt+p` | Pause / resume all bindings |
| `ctrl+alt+pause` | Panic (cancel in-flight macro) |

Tray color: green = armed, amber = paused, red = config/runtime fault.

## Tests (portable)

Core logic (config, hotkey parse, action queue, cancel) runs on any OS:

```bash
dotnet test tests/KerbKeys.Core.Tests
```

## Publish a single-file exe

```powershell
dotnet publish src/KerbKeys.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

Output: `src/KerbKeys.App/bin/Release/net8.0-windows/win-x64/publish/KerbKeys.exe`

## Config

Hot-reloads when the file changes. Invalid bindings are disabled and logged; the process does not crash.

Action `type` values: `launch`, `focusOrLaunch`, `toggleApp`, `close`, `runExe`, `keys`, `text`, `delay`, `uiaClick`, `imageClick` (not in this slice), `clickAt`, `macro`.

Grok Bot `path` / `processName` / mic button `name` in the default config are **placeholders**. Confirm them with Inspect.exe or Accessibility Insights before relying on `ctrl+alt+g`.

KerbKeys never elevates. It cannot send input into an elevated window (UIPI) unless it is also elevated — the log warns when a foreground switch is blocked.

## Fonts

Silkscreen and JetBrains Mono (OFL) are embedded for the KSP2-style UI.

## Repo layout

- `src/KerbKeys.Core` — config, hotkeys, action engine, safety
- `src/KerbKeys.App` — WPF editor, tray, `RegisterHotKey`, SendInput, UI Automation
- `tests/KerbKeys.Core.Tests`

Made by [greybord](https://github.com/Greybeardyt).
