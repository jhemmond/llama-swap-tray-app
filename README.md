# llama-swap tray

A Windows tray supervisor for **llama-swap** — a llama.cpp `llama-server` build
with `--watch-config` model hot-swapping. The tray app spawns the server,
watches it, offers start flags / a config editor / a live log view in a
Settings window, and kills the server's entire process tree on exit.

> The `llama-swap.exe` server binary is **not compiled from this repo** —
> it ships pre-built. This repo contains the tray app that wraps it.

## Features

- Gets rid of the Terminal Window
- Config is entirely from the app itself. There's a settings section with an editor
- Logs can be viewed from the app
- You can Stop, Pause, Resume, and Restart the server right from the Tray Icon
- The Memory Footprint is tiny at 17 MB

<img width="238" height="201" alt="image" src="https://github.com/user-attachments/assets/aaa8318a-7724-4505-aaa7-04f55af58e98" />

<img width="771" height="600" alt="image" src="https://github.com/user-attachments/assets/877b704f-a7be-4587-8013-ad0832b35dfd" />

<img width="911" height="1092" alt="image" src="https://github.com/user-attachments/assets/ac8a9035-5331-4758-b632-586909bad2e1" />

<img width="906" height="1096" alt="image" src="https://github.com/user-attachments/assets/7e75dcc2-0738-4528-bb27-d824848682d6" />

<img width="739" height="143" alt="image" src="https://github.com/user-attachments/assets/702ea935-a1b3-496a-9edd-fde5a5e0d0ad" />

<img width="763" height="91" alt="image" src="https://github.com/user-attachments/assets/520470ec-c699-40dc-bc0b-21e066bd61fc" />


## Requirements

- Windows x64
- .NET 8 Desktop Runtime (`Microsoft.WindowsDesktop.App` 8.x)
- `llama-swap.exe` (the server binary) in the same directory as the tray exe
- a `config-llamacpp.yaml` in the same directory (see [Config](#config))

## Build & deploy

Run from the repo root:

1. `dotnet publish src-tray\llama-swap-tray.csproj -c Release -o publish`
2. Copy `publish\llama-swap-tray.exe` to the repo root (next to `llama-swap.exe` + the yaml)
3. Run `llama-swap-tray.exe`

The server auto-starts with the args from `llama-swap-tray.json` (default
`0.0.0.0:9999`, `--watch-config`, the yaml next to the exe) and the tray icon
appears. Stopping the tray (or OS logoff) kills the server's **entire process
tree**.

## Tray & Settings

Right-click the tray icon:

- **Pause / Resume** — pauses the server's inference
  (`POST /api/models/pause` / `POST /api/models/resume`); pause state is read
  from the SSE snapshot at `GET /api/events` (`pauseChanged`).
- **Settings…** — three tabs:
  - **Server** — the start flags: host, port, config file picker
    (required fields marked with a red `*`).
  - **Config Editor** (default tab) — edits the yaml in place: Save/Reload,
    the "Apply Config Live:" checkbox (`--watch-config`), and an
    unsaved-changes flag (`*` in the title + a warning line under the editor;
    closing with unsaved edits prompts save/discard/keep).
  - **Log** — read-only live view of `llama-swap.log` (1 s tail, with a
    "Follow latest:" pin that keeps the view at the bottom).
- **Apply** saves `llama-swap-tray.json` and restarts the server automatically
  if the args changed.
- **Web UI**: `http://<your-lan-ip>:<port>/ui/#/models`

## Config

- `config-llamacpp.yaml` — server model config: `macros` (note `${PORT}`,
  substituted per model from `startPort`), `models` (`ttl` = auto-unload
  seconds, `unlisted: true` hides a model from the UI list), and `groups`
  (`swap: true` = one model at a time within the group; `exclusive: true` =
  unload all other groups when this group runs). Hot-reloaded while the server
  runs (`--watch-config`, ~2 s poll). Machine-specific (absolute paths, LAN
  IPs) — intentionally gitignored; write your own.
- `llama-swap-tray.json` — tray server settings (listen host/port,
  `--watch-config`, config file path), written when you save from the tray's
  Settings window. If missing, the tray starts with the defaults above.
  Machine-specific — intentionally gitignored.

## Verification (no test project — use these)

| Flag | What it does |
|---|---|
| `llama-swap-tray.exe --smoke-test [port]` | default 9998. Starts the **real** server, waits for listen (30 s), stops it, waits for the port to close. Exit 0 = pass, 1 = fail, 2 = bad setup, 3 = port in use. Must be the root copy (needs `llama-swap.exe` + yaml next to it). |
| `llama-swap-tray.exe --menu-test` | Visual check of the tray menu theme; writes `menu-theme-test.png` + `menu-test-diag.txt`. |
| `llama-swap-tray.exe --settings-test` | Visual check of the Settings window theme/layout; writes `settings-theme-test.png`, `settings-server-test.png`, `settings-log-test.png` + `settings-test-diag.txt`. Exit 0 = pass, 1 = layout check failed, 2 = off screen, 3 = occluded by another window (close it and re-run). |

All flags are handled before the single-instance mutex and the tray UI.

## Layout

- `src-tray/` — the only source project (`llama-swap-tray.csproj`,
  net8.0-windows, WinForms, framework-dependent single-file, win-x64).
  Entrypoint `Program.cs`; all user-facing constants live in `Config.cs`,
  runtime server settings in `AppSettings.cs`.
- `llama-swap.log` — combined tray + server stdout/stderr log, timestamped,
  capped at 1000 lines or 7 days (whichever hits first); when a cap is hit it
  rotates to `llama-swap.log.1` (previous segment overwritten).
