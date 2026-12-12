<p align="center">
  <img src="docs/icon.png" width="128" alt="ClipLine icon">
</p>

<h1 align="center">ClipLine</h1>

<p align="center">
  <b>Your screenshots, on the clothesline.</b><br>
  A tiny background app for Windows and macOS: every new screenshot is pegged onto an animated clothesline that shoots out from the left edge of your screen.
</p>

<p align="center"><i>Created by GKR Studio</i></p>

---

## How it works

![ClipLine demo](docs/demo.gif)

A new screenshot arrives → the arrow appears on the left edge → click it and the line shoots out. Click a card to copy it, drag it into any app, right-click for more, and scroll to move along the line. ([MP4 version](docs/demo.mp4))

![ClipLine — light theme](docs/screenshots/line-light.png)

![ClipLine — dark theme](docs/screenshots/line-dark.png)

## Features

- **Lives in the background.** It sits in the tray (Windows) or the menu bar (macOS), with no taskbar or Dock icon.
- **Edge arrow.** A small arrow appears on the left edge of the screen as soon as a new screenshot arrives. Click it and the line shoots out. You can drag the arrow up or down, and the rope starts at its height.
- **Physics.** The line and cards move at 60 FPS with spring-based launch, swinging cards, wind and rope ripples.
- **Screenshots are picked up automatically:**
  - The Windows *Screenshots* folder (Win + PrtScn) or the macOS screenshot location (⌘⇧3 / ⌘⇧4).
  - The desktop, if you turn that on.
  - A custom folder of your choice.
  - The clipboard, for Win + Shift + S and the Snipping Tool. Copies that contain text (Word, Excel, the browser …) are skipped unless you turn that on.
- **Working with a card:**
  - **Click** copies the image, with a little peg hop and a "Copied" toast.
  - **Double-click** opens the image.
  - **Drag** it into any app (chat, mail, Figma, Explorer/Finder …).
  - **Right-click** opens a menu: Copy, Open, Show in folder, Remove from line.
  - Scroll the mouse wheel to move along the line horizontally.
- **Settings:**
  - Language: Dutch, English or Turkish.
  - Theme: System, Light or Dark.
  - Max items on the line: 10, 20, 30 or 50.
  - Launch speed: Slow, Normal or Fast.
  - Wind: Off, Light or Medium.
  - Launch at startup, clipboard capture, open on hover, always show the arrow, and a custom folder.
- **In-app updates.** ClipLine checks GitHub for new releases at start and every 6 hours. When there is one, an **Update to …** item appears in the tray/menu-bar menu, and **Update now** appears in Settings. You can turn the automatic check off.

| Light | Dark |
|:---:|:---:|
| ![Settings — light](docs/screenshots/settings-light.png) | ![Settings — dark](docs/screenshots/settings-dark.png) |

## Install

### Windows

Open **PowerShell** and paste:

```powershell
irm https://github.com/gokerbekir66/ClipLine/releases/latest/download/install-windows.ps1 | iex
```

It installs ClipLine in your user folder (no admin rights needed), adds it to the Start menu and starts it.

### macOS

Open **Terminal** and paste:

```bash
curl -fsSL https://github.com/gokerbekir66/ClipLine/releases/latest/download/install-mac.sh | bash
```

It installs ClipLine into Applications and starts it (macOS 13 or newer, Apple Silicon and Intel).

Or download the ZIP for your system from the [latest release](https://github.com/gokerbekir66/ClipLine/releases/latest).

Run the same command again to update.

## Build from source

- **Windows:** you need the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0). In the `ClipLine-Windows` folder, run `dotnet run`.
- **macOS:** you need the Xcode Command Line Tools. In the `ClipLine-macOS` folder, run `bash build.sh --run`.

<details>
<summary>Startup flags and file locations (Windows)</summary>

| Flag | What it does |
|---|---|
| `--open` | Opens the line right after start |
| `--settings` | Opens the settings window at start |
| `--export-icon <dir>` | Writes `AppIcon-1024.png` and `ClipLine.ico` to `<dir>` |
| `--demo <dir> --lang en --theme Dark` | Shows only the images in `<dir>` and writes nothing to disk |

| What | Path |
|---|---|
| Settings | `%APPDATA%\ClipLine\settings.json` |
| Log | `%LOCALAPPDATA%\ClipLine\clipline.log` |
| Clipboard captures | `%LOCALAPPDATA%\ClipLine\Clips` |

</details>

## Project layout

```
ClipLine-Windows/   C# .NET 8 WPF app
  Core/             physics, settings, store, folder watcher, clipboard, localisation, theme, icon
  UI/               edge arrow, clothesline window, hanging cards, drag ghost, settings
ClipLine-macOS/     Swift + SwiftUI + AppKit app
  Sources/          same structure and physics as Windows
  build.sh          swiftc build → ClipLine.app
docs/               README images
```

Both versions use the same physics constants, layout and `settings.json` keys, so they look and behave the same.

---

<p align="center">Created by <b>GKR Studio</b></p>
