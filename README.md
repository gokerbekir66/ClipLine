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
  - The clipboard, for Win + Shift + S and the Snipping Tool.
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

| Light | Dark |
|:---:|:---:|
| ![Settings — light](docs/screenshots/settings-light.png) | ![Settings — dark](docs/screenshots/settings-dark.png) |

## Windows

**Requirements:** Windows 10/11 and the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

Clone and run:

```powershell
git clone https://github.com/gokerbekir66/ClipLine.git
```

```powershell
cd ClipLine\ClipLine-Windows
```

```powershell
dotnet run
```

Build a standalone release (single `ClipLine.exe`, no .NET install needed on the target PC):

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

The app then runs from `publish\ClipLine.exe`.

Useful flags:

| Flag | What it does |
|---|---|
| `--open` | Opens the line right after start |
| `--settings` | Opens the settings window at start |
| `--export-icon <dir>` | Writes `AppIcon-1024.png` and `ClipLine.ico` to `<dir>` |
| `--demo <dir> --lang en --theme Dark` | Shows only the images in `<dir>` and writes nothing to disk (used for these screenshots) |

```powershell
dotnet run -- --open
```

Where it keeps its files:

| What | Path |
|---|---|
| Settings | `%APPDATA%\ClipLine\settings.json` |
| Log | `%LOCALAPPDATA%\ClipLine\clipline.log` |
| Clipboard captures | `%LOCALAPPDATA%\ClipLine\Clips` |

## macOS

**Requirements:** macOS 13 or newer, and the Xcode Command Line Tools. No Xcode project is needed.

```bash
xcode-select --install
```

```bash
git clone https://github.com/gokerbekir66/ClipLine.git
```

```bash
cd ClipLine/ClipLine-macOS
```

To build `ClipLine.app` (a universal binary for Apple Silicon and Intel) into `build/`:

```bash
bash build.sh
```

To build and launch it:

```bash
bash build.sh --run
```

To build it, copy it into `/Applications` and launch it:

```bash
bash build.sh --install
```

The app is ad-hoc signed. On the first launch, macOS may say it can't verify the developer. Right-click `ClipLine.app`, choose **Open**, then choose **Open** again. You can also run:

```bash
xattr -dr com.apple.quarantine /Applications/ClipLine.app
```

On macOS the right-click menu on a card also opens with Ctrl + click or a two-finger tap.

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
