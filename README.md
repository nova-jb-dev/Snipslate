<p align="left">
  <img src="src/SnipSlate/Assets/SnipSlate.png" alt="SnipSlate Icon" width="64" align="absmiddle" />
</p>

# SnipSlate

A fast, open-source Windows screen capture, scrolling capture, persistent annotation editor, and MP4 video recorder inspired by Snagit 2018 — built with .NET 8 WPF and packaged as both a Windows Installer (`SnipSlate-Setup.exe`) and a portable standalone `.exe`.

## Download

[![Download SnipSlate Installer](https://img.shields.io/badge/Download_Installer-SnipSlate--Setup.exe-2563EB?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/nova-jb-dev/Snipslate/releases/latest/download/SnipSlate-Setup.exe)
[![Download Portable EXE](https://img.shields.io/badge/Download_Portable-SnipSlate.exe-1E293B?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/nova-jb-dev/Snipslate/releases/latest/download/SnipSlate.exe)

- **Windows Installer (`SnipSlate-Setup.exe`)** *(Recommended)* — installs per-user (no admin required), adds Start Menu shortcut, registers in **Apps → Installed apps**, and enables Windows Startup.
- **Portable Single `.exe` (`SnipSlate.exe`)** — run directly with no installation.

---

## Features

### Photo Mode
- **Global Hotkey (`Ctrl+Q`, customizable):** Instantly hides all SnipSlate windows (Editor, Settings, Library) and freezes every monitor behind a borderless crosshair overlay.
- **Checkerboard Selection & Dimensions:** Drag to select any region with a visible black-and-white checkerboard border, dimmed outer backdrop, and live pixel size readout.
- **Right-Click Window Snapping:** Hover to preview any visible application window (using DWM extended frame bounds) and **right-click** to snap directly to that window.
- **All-Screens Capture Key (`Q`, customizable):** Press the configured key while the overlay is open to capture all monitors immediately.
- **Scroll Capture (toggleable in Settings):**
  - Automatically scrolls down a selected webpage or document, detects vertical overlap (ignoring sticky top/bottom headers and footers), and stitches frames into a single tall PNG.
  - Stop anytime via `Esc` or **Stop & Stitch**, or let it finish automatically at the bottom of the page.
  - **Instant Capture Mode:** Disable **Enable Scroll Capture** in Settings to skip the post-selection action bar so dragging a region or right-clicking a window saves and opens the editor immediately without pressing `Enter`.

### Video Mode
- **Global Hotkey (`Ctrl+Shift+Q`, customizable):** Uses the same region/window picker, then displays a click-through recording frame and floating control bar.
- **Clean Capture:** Uses `WDA_EXCLUDEFROMCAPTURE` so SnipSlate's recording border and floating control bar never appear in your recorded video.
- **Floating Controls:**
  - **Record** (red button) to start capturing.
  - **Pause / Resume** (paused time is cleanly omitted from the output MP4) and **Stop**.
  - **Restart** to discard the current take and immediately re-record the same region.
  - **Discard** (bin button) to abandon without saving.
  - **Save MP4** to finalize a compressed H.264 `.mp4` (`libx264`, `yuv420p`, `+faststart`) in your screenshots folder and open it in the built-in player.

### Editor & Persistent Annotations
- **Annotation Tools:** `Select`, `Arrow`, `Box` (Rectangle), `Circle` (Ellipse), `Line`, `Pen`, `Highlight`, `Text`, and `Blur` (pixelation redaction).
- **Live Styling:** 7 quick color swatches + Windows **Custom...** color dialog, adjustable **Stroke** width (`1–18`), and **Text** size (`10–48`). Selecting an existing annotation lets you recolor or resize it live.
- **Non-Destructive & Persistent Edits:**
  - Annotations save automatically when switching images, starting a new capture, saving, or closing—rendering the `.png` on disk while keeping editable vector metadata (`%LOCALAPPDATA%\SnipSlate\annotations`) and clean originals (`%LOCALAPPDATA%\SnipSlate\originals`).
  - Re-opening an annotated image later (even after restarting SnipSlate) reloads every arrow, box, blur block, and text box as live draggable, editable, and deletable objects.
  - **Inline Text Editing:** Click with `Text` to type (`Esc` or `Ctrl+Enter` to commit); click with `Text` or double-click in `Select` mode to edit existing text.
  - **Delete Annotations:** Press `Delete`, click **🗑 Delete** in the toolbar, or right-click an annotation → **Delete Selected Annotation**.
- **Zoom & Navigation:**
  - **`Ctrl + Scroll Wheel`** zooms smoothly in/out (`10%–600%`) centered around the cursor, alongside **Fit**, **100%**, `-`, and `+` buttons.
  - **Undo (`Ctrl+Z`)**, **Redo (`Ctrl+Y`)**, **Clear**, **Save (`Ctrl+S`)**, **Save Copy As...**, and **Copy Image (`Ctrl+C` or right-click)**.
- **Built-In Video Viewer:** Selecting an `.mp4` opens an integrated player with Play/Pause, Stop, scrub bar, and duration readout.
- **Open in File Explorer:** Highlights the active image or video directly in Windows File Explorer (`explorer.exe /select`).

### Carousel & In-App Library
- **Recent Captures Carousel:** Displays your latest captures (default `20`, configurable) strictly ordered **newest on the left → oldest on the right**, moving only the selection highlight when switching items.
- **Dock Bottom / Dock Side:** Toggle the carousel between the bottom strip and the right sidebar.
- **Carousel Right-Click Menu:** Right-click any thumbnail to **Copy** (annotated image or video file), **Save As...**, **Open in File Explorer**, or **Delete**.
- **In-App Library & Folder Access:** Click **Open Folder** to open the screenshots directory in Explorer, or **In-App Library** to browse, search by filename, and filter (`All` / `Photos` / `Videos`) all captures in the folder and load any item back into the editor.

### Tray, Startup & Naming
- **Auto-Naming & Storage:** Saves automatically to `Pictures\SnipSlate\screenshots` (configurable) using `img_DD_MM_YY_HH_MM.png` and `vid_DD_MM_YY_HH_MM.mp4` (with `_01`, `_02` collision suffixes if captured within the same minute).
- **System Tray:** Closing the editor hides SnipSlate to the system tray (single-instance) so global shortcuts remain active. Right-click the tray icon to launch Photo/Video capture, open the editor, open the screenshots folder, open Settings, or exit.
- **Windows Startup Apps Integration:** When running the published `SnipSlate.exe`, it automatically registers and enables itself in **Windows Startup Apps** (`HKCU\Software\Microsoft\Windows\CurrentVersion\Run` with `--startup`), booting quietly into the system tray.

---

## Settings Reference

Open **Settings** from the editor toolbar or tray menu. All options persist across restarts in `%APPDATA%\SnipSlate\settings.json`:

| Section | Setting | Default | Description |
| :--- | :--- | :--- | :--- |
| **Hotkeys** | Photo Capture Shortcut | `Ctrl+Q` | Global hotkey (`Ctrl` / `Shift` / `Alt` + key) to start Photo Mode |
| | Video Capture Shortcut | `Ctrl+Shift+Q` | Global hotkey to start Video Mode |
| | Overlay Full-Screen Capture Key | `Q` | Key pressed while the capture overlay is open to capture all monitors |
| | Enable Scroll Capture | `On` | Shows the post-selection action bar with Scroll Capture; turn off for instant capture on mouse release / right-click |
| | Launch on Windows Startup | `On` (for `.exe`) | Registers `SnipSlate.exe --startup` in Windows Startup Apps (starts in system tray) |
| **Storage & Carousel** | Screenshots Folder | `Pictures\SnipSlate\screenshots` | Destination folder for all saved photos and MP4 recordings |
| | Recent Carousel Limit | `20` | Number of recent items (`5–100`) shown in the carousel |
| **Video Recording** | Frame Rate (FPS) | `30` | Capture frame rate (`10–60`) for MP4 recording |
| | Quality (CRF) | `23` | H.264 Constant Rate Factor (`16–32`; lower = higher quality, larger file) |
| | FFmpeg Executable | Auto-detected | Path to `ffmpeg.exe`, with **Browse** and one-click **Auto-Get** downloader |
| **Editor Preferences** | Tool, Color, Stroke, Text Size, Dock | `Arrow`, `#FF3B30`, `3`, `18`, Bottom | Automatically saved as you use the editor toolbar |

---

## Keyboard Shortcuts

| Shortcut | Where | Action |
| :--- | :--- | :--- |
| `Ctrl+Q` *(customizable)* | Global | Start Photo Capture |
| `Ctrl+Shift+Q` *(customizable)* | Global | Start Video Capture |
| `Q` *(customizable)* | Capture Overlay | Capture all screens immediately |
| `Enter` | Capture Overlay | Confirm current selection |
| `Esc` | Capture Overlay / Scroll Capture | Cancel capture (or stop & stitch scroll capture) |
| `Ctrl+C` | Editor | Copy annotated image to clipboard |
| `Ctrl+S` | Editor | Save current image & annotations |
| `Ctrl+Z` / `Ctrl+Y` | Editor | Undo / Redo annotation |
| `Delete` | Editor | Delete selected annotation |
| `Ctrl + Scroll Wheel` | Editor | Zoom in / out around cursor (`10%–600%`) |
| `Esc` / `Ctrl+Enter` | Inline Text Box | Finish editing text |

---

## Building on Windows (Single `.exe`)

Requires [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) on Windows 10/11:

```powershell
# Run in debug
dotnet run --project src/SnipSlate/SnipSlate.csproj

# Publish a single standalone SnipSlate.exe
dotnet publish src/SnipSlate/SnipSlate.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -o publish/win-x64
```

> **Note on FFmpeg:** If `src/SnipSlate/Assets/ffmpeg.exe` is present during publish (as done automatically in GitHub Actions), it is embedded inside the single `SnipSlate.exe`. Otherwise, SnipSlate checks `PATH`, WinGet/Program Files, or offers a one-click auto-download into `%LOCALAPPDATA%\SnipSlate\bin\ffmpeg.exe`.

---

## Data & Logs Locations

- **Settings:** `%APPDATA%\SnipSlate\settings.json`
- **Editable Annotation Sidecars & Originals:** `%LOCALAPPDATA%\SnipSlate\annotations` and `%LOCALAPPDATA%\SnipSlate\originals`
- **Crash / Diagnostic Logs:** `%LOCALAPPDATA%\SnipSlate\logs\snipslate.log`
- **Auto-Downloaded FFmpeg:** `%LOCALAPPDATA%\SnipSlate\bin\ffmpeg.exe`

---

## GitHub Actions CI & Releases

Pushing to `main` triggers [.github/workflows/build.yml](.github/workflows/build.yml) on `windows-latest`, which automatically downloads FFmpeg, compiles the standalone `SnipSlate.exe`, and uploads it as a build artifact. Pushing a version tag (e.g. `git tag v1.0.0 && git push origin v1.0.0`) creates a GitHub Release with `SnipSlate.exe` attached.

## License

[MIT](LICENSE)
