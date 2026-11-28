# llama-swap

Windows-only deploy directory for the **llama-swap** server (a llama.cpp `llama-server`
build with `--watch-config` model hot-swapping) plus a C# WinForms tray supervisor that
spawns, watches, and kills it. No git, no CI, no unit-test framework.

## Layout

- `llama-swap.exe` — pre-built **server** binary. **Not compiled from this repo** (no
  source for it lives here). The tray app launches it. Do not confuse it with the tray app
  (different exe, similar name).
- `config-llamacpp.yaml` — server model config (macros / models / groups). Hot-reloaded
  while the server runs (`--watch-config`, ~2s poll). Machine-specific: absolute paths under
  `C:\path\to\llama-cpp` and LAN IPs. View/edit it from the tray's Settings window.
- `llama-swap-tray.json` — tray server settings (listen host/port, `--watch-config`,
  config file path), written when the user saves from the tray's Settings window. If
  missing, the tray starts with the defaults below.
- `src-tray/` — the only source project (`llama-swap-tray.csproj`, net8.0-windows, WinForms,
  framework-dependent single-file, win-x64). Entrypoint `Program.cs`; **all user-facing constants
  live in `Config.cs`** (exe/log filenames, ports); runtime server settings live in
  `AppSettings.cs` (loaded from `llama-swap-tray.json`, edited via the Settings window).
- `llama-swap.log` — combined tray + server stdout/stderr log, timestamped, capped at
  1000 lines or 7 days (whichever hits first); when a cap is hit it rotates to
  `llama-swap.log.1` (previous segment overwritten). Caps live in `Config.cs`
  (`MaxLogLines`, `MaxLogAgeDays`).

## Build & deploy (run from repo root)

1. `dotnet publish src-tray\llama-swap-tray.csproj -c Release -o publish`
   → `publish\llama-swap-tray.exe`
2. **Copy that exe to the repo root.** The tray resolves `llama-swap.exe` and
   `config-llamacpp.yaml` from its own directory (`AppContext.BaseDirectory`); if either is
   missing it shows an error balloon and never starts the server, with no retry.
3. `llama-swap-tray.exe` — auto-starts the server with the args from `llama-swap-tray.json`
   (default `0.0.0.0:9999`, `--watch-config`, the yaml next to the exe) and opens the tray icon.

## Verification (no test project — use these)

- `llama-swap-tray.exe --smoke-test [port]` — default 9998; starts the **real** server, waits
  for listen (30 s), stops it, waits for the port to close. Writes `smoke-test-result.txt`;
  exit 0 = pass, 1 = fail, 2 = bad setup, 3 = port in use. Must be the root copy (it needs
  `llama-swap.exe` + yaml next to it).
- `llama-swap-tray.exe --menu-test` — visual check of the tray menu theme; writes
  `menu-theme-test.png` + `menu-test-diag.txt`.
- `llama-swap-tray.exe --settings-test` — visual check of the Settings window theme/layout
  (dark theme, editor fills its tab, Save/Reload and Cancel/Apply rows aligned, Server tab
  fields compact, Log tab viewer fills its tab and live-tails the log); writes
  `settings-theme-test.png` (editor tab) +
  `settings-server-test.png` (server tab) + `settings-log-test.png` (log tab) +
  `settings-test-diag.txt`; exit 0 = pass, 1 =
  layout check failed, 2 = off screen, 3 = occluded by another window (close it and re-run).
- All flags are handled before the single-instance mutex and the tray UI (see `Program.cs`).

## Runtime facts

- Runtime dependency: the tray exe is a **framework-dependent** publish and requires the
  **.NET 8 Desktop Runtime** (`Microsoft.WindowsDesktop.App` 8.x) to be installed — this
  box has 8.0.34 (machine-wide). Without it the tray shows an
  "You must install or update .NET" dialog and never starts the server.
- Tray spawns: `llama-swap.exe -listen <host>:<port> [--watch-config] -config "<config file>"`,
  built by `AppSettings.ServerArgs` from `llama-swap-tray.json` (defaults: `0.0.0.0:9999`,
  `--watch-config` on, the yaml next to the exe).
- Right-click tray → **Settings…**: tab "Server" (first) has the start flags — host, port,
  config file picker (required fields marked with a red `*`); tab "Config Editor" (second,
  the default tab) edits the yaml in place: Save/Reload, the "Apply Config Live:" checkbox
  (`--watch-config`), and an unsaved-changes flag (`*` in the title + a warning line under
  the editor; closing with unsaved edits prompts to save/discard/keep). Apply saves
  `llama-swap-tray.json` and restarts the server automatically if the args changed (it does
  not write the yaml — that is Save's job); tab "Log" (third): read-only live view of
  `llama-swap.log` (1 s tail; the "Follow latest:" pin keeps the view at the bottom).
  The window is resizable/maximizable; when the
  system is in dark mode it uses the tray menu palette (`FormTheme`, follows
  `MenuTheme.IsDark`).
- Web UI: `http://<your-lan-ip>:<port>/ui/#/models` (host = the listen host when it is
  specific, else the machine's LAN IP — `AppSettings.UiUrl`; port from settings).
- Pause/resume: `POST /api/models/pause` / `POST /api/models/resume`; pause state read from the
  SSE snapshot at `GET /api/events` (`pauseChanged`).
- Single instance enforced by mutex `Local\llama-swap-tray-single-instance`.
- Stopping the tray (or OS logoff) kills the server's **entire process tree**
  (`taskkill /F /T`, see `ServerController`).
- Listen port already bound → server exits with code 1 and the tray reports Failed; check
  `llama-swap.log`.
- yaml semantics: `${PORT}` is substituted per model (base `startPort: 9290`); `ttl` =
  auto-unload seconds; `unlisted: true` hides a model from the UI list; group `swap`/`exclusive`
  control model loading (see comments in the yaml).
