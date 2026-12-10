# ThumbBar

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Windows](https://img.shields.io/badge/Windows-10%20%2F%2011%20(.NET%2010)-0078D6.svg)](https://github.com/water-fall-lu/ThumbBar/releases)
[![Buy Me a Coffee](https://img.shields.io/badge/Buy%20Me%20a%20Coffee-waterfall-FFDD00?logo=buy-me-a-coffee&logoColor=black)](https://buymeacoffee.com/waterfall)

**English** | [简体中文](README_ZH.md)

**ThumbBar** is a lightweight, 100% offline, zero-ad Windows desktop touch-shortcut bar designed for one-handed thumb ergonomics — built for Windows tablets, touch monitors, USB-C external displays, and Remote Desktop (RDP) workflows alongside voice input tools.

---

## Why ThumbBar?

When controlling a Windows PC from a tablet (via USB-C direct display or RDP) and using voice dictation for most text entry, you rarely need a full on-screen keyboard — except for a handful of high-frequency keys like **Voice Trigger**, **Enter**, **Backspace**, **Arrow Keys**, **Window Switcher**, or **Copy/Paste/Undo**. Popping up Windows' full Touch Keyboard just to hit Backspace or `Ctrl+Z` covers half the screen and breaks your flow.

**ThumbBar** docks discreetly along the left or right screen bezel with a zero-focus-stealing concentric glass shell, expanding radial thumb-arc folders right inside your natural thumb sweep — **100% offline, zero telemetry, MIT open-source**.

---

## Key Features

### 1. Concentric Edge-Docked Glass Shell & Direct Drag
- **Zero-Focus Stealing (`WS_EX_NOACTIVATE`)**: Tap any key without ever taking focus away from your active editor, browser, or IME.
- **Direct Edge Drag & Full-Capsule Morph**: Drag any outer button slightly to reposition vertically, pull away from the bezel into a floating glass capsule to snap to the opposite screen edge, or flick outward toward the bezel to tuck it into a slim edge tab.
- **Auto-Collapse Mode**: Optionally rest ThumbBar as a slim edge tab, slide out when needed, and smoothly retract into the bezel after use — complete with a top miniature temporary pin orb (`🔒`).

### 2. Head-Anchored Radial Thumb-Arc Folders
- Group secondary shortcuts into one or more **Arc Folders** placed anywhere along the outer bar.
- Tapping a folder blooms a compact 60°–80° curved thumb drawer outward from the tapped orb (which smoothly turns into the `✕` Close orb), with smooth inertial arc scrolling, an external curved scrollbar, and an independent satellite **Lock** orb (`🔒`) to keep the drawer open across multiple clicks.
- Clicking or tapping outside (including inside already-focused Electron/browser apps via mouse or touch) automatically retracts unlocked drawers.

### 3. Inner Pop-Out Dual-Mode Direction Pad
- Blooms cleanly **inward** away from the screen edge so all four directions have generous, symmetrical thumb travel:
  - **1:1 Relative Touchpad Slide**: Glide anywhere on the glass disc to move the text cursor smoothly (with smart axis-drift damping for horizontal text editing).
  - **Precision D-Pad Tap & Hold**: Tap any quadrant (`↑ ↓ ← →`) for single-character stepping, or hold for smooth accelerating repeat.

### 4. Sticky Hold-to-Lock Modifiers & Finger-Safe HUD
- Hold `Ctrl`, `Shift`, or `Alt` to fill a circular lock ring (mirrored on a floating finger-safe HUD above your thumb so small keys are never hidden under your finger). Once locked, tap another key or click/scroll freely; tap the modifier again to release.

### 5. Per-App Scenes, Shared Templates & Synced Reference Blocks
- Automatically switches key sets based on the active foreground `.exe`.
- Build reusable **Shared Templates** and insert live **Synced Reference Blocks** into app-specific scenes (with cycle protection and one-click *Detach to Copy*), duplicate existing scenes, or batch-push a key across multiple scenes.

### 6. Per-Monitor DPI V2 & 1-Stroke Thumb Calibration
- Crisp **Per-Monitor V2 DPI** rendering across mixed-DPI screens, USB-C tablets, and RDP sessions — never blurry after switching displays.
- Bind independent edge dock, sizing, auto-collapse, or **Auto-Hide** profiles per monitor fingerprint (e.g., automatically hide on a non-touch laptop screen).
- **1-Stroke Thumb Comfort Calibration**: Draw one natural thumb arc on screen to auto-compute button size, arc radius, and sweep angle for that display.
- **80+ Built-in Pure SVG Vector Icons**: Searchable vector icon picker with automatic shortcut auto-naming (e.g., `Win+V`).

### 7. Dual Input Engine (Driverless + Optional Built-in HID Driver)
- **Standard Hardware ScanCode (`SendInput`)**: Works immediately out of the box with zero drivers.
- **Driver-Level HID Engine (Interception)**: Bundles the open-source [oblitum/Interception](https://github.com/oblitum/Interception) driver for one-click install/uninstall right inside Settings — enabling hardware-level shortcuts required by apps like Doubao Voice Input (`RAlt + Space`), with automatic **session-aware slot tracking** across Local USB-C and Phone/Tablet RDP reconnects.

---

## Privacy & Offline Operation

- **100% Local & Offline**: ThumbBar makes zero network requests, contains zero ads, and collects zero telemetry or keystroke logs.
- All user settings live locally in `%AppData%\ThumbBar\config.json`.

---

## Requirements & Installation

- **Windows 10 / Windows 11 (x64)**
- Download the latest release from [Releases](https://github.com/water-fall-lu/ThumbBar/releases):
  - **`ThumbBar-win-x64-standalone.exe`**: Self-contained single-file executable — double-click and run immediately (no runtime installation required).
  - **`ThumbBar-win-x64-net10.exe`**: Compact single-file executable (~1.1 MB) for PCs that already have the [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0) installed.
- **Bilingual UI**: Automatically follows your Windows display language (**English** / **简体中文**), with manual override in Settings.
- *(Optional for Doubao Voice / anti-injected hotkeys)*: Open **Settings → Input & General → Install Built-in HID Driver**, then reboot Windows once.

---

## Default Outer Bar & Arc Layout

| Position | Key / Folder | Default Action |
| :--- | :--- | :--- |
| **1** | **Voice** (`🎤`) | `RAlt + Space` (Doubao toggle-to-speak shortcut, customizable) |
| **2** | **Enter** (`↵`) | `Enter` |
| **3** | **Backspace** (`⌫`) | `Backspace` (tap or hold auto-repeat) |
| **4** | **Direction Pad** (`✥`) | Inner pop-out 1:1 touchpad + D-Pad |
| **5** | **Window Picker** (`⊞`) | `LCtrl + LAlt + Tab` |
| **6** | **Show Desktop** | `LWin + D` |
| **7** | **Edit Folder** (`✎`) | Radial arc: Copy, Paste, Select All, Undo, Cut, Delete, Sticky `Ctrl`, Sticky `Shift` |

Everything can be freely reordered, re-iconed, or customized per app in **Settings**.

---

## Building from Source

Requires the **.NET 10 SDK** on Windows:

```powershell
# Compact single-file build (requires .NET 10 Desktop Runtime)
dotnet publish ThumbBar.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=None -o publish/net10

# Self-contained single-file build (zero prerequisites)
dotnet publish ThumbBar.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -o publish/standalone
```

---

## Support

ThumbBar is completely free, open-source (MIT), and ad-free. If it makes using your Windows tablet or touchscreen more enjoyable, voluntary tips are always appreciated (100% voluntary with no paid perks or obligations attached):

- **Buy Me a Coffee (Card / Apple Pay / Google Pay)**: [buymeacoffee.com/waterfall](https://buymeacoffee.com/waterfall)

| Buy Me a Coffee | WeChat Tip (微信赞赏) |
| :---: | :---: |
| <img src="docs/assets/buymeacoffee_qr.png" width="200" alt="Buy Me a Coffee QR" /> | <img src="docs/assets/wechat_donate.jpg" width="200" alt="WeChat Tip QR" /> |

---

## License

Released under the [MIT License](LICENSE). Copyright (c) 2026 [waterfall](https://github.com/water-fall-lu).
