# PicoPeg

[![Platform](https://img.shields.io/badge/platform-macOS%2014%2B-007AFF.svg)](https://www.apple.com/macos/)
[![Windows](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64%20%2B%20ARM64-0078D4.svg)](windows/docs/README.md)
[![Swift](https://img.shields.io/badge/Swift-6.0-F05138.svg)](https://swift.org)
[![Language](https://img.shields.io/badge/UI-English%20%7C%20%E7%AE%80%E4%BD%93%E4%B8%AD%E6%96%87-38B6FF.svg)](README.zh-CN.md)
[![License: MIT](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)

**English** | [简体中文](README.zh-CN.md)

**PicoPeg** (formerly ScreenMark) lets you hang screenshots and recordings on a clothesline, ready to drag into another app.

Annotate your screen, pin screenshots, and record a region on macOS and [Windows](windows/docs/README.md). Both versions support **English and Simplified Chinese**. This guide covers the macOS menu bar app, built with **Swift 6, AppKit, CoreGraphics, SwiftUI, and ScreenCaptureKit**.

**[PicoPeg v1.2.8](https://github.com/ricardo0wu/PicoPeg/releases/tag/v1.2.8)** · [Download for Mac](https://github.com/ricardo0wu/PicoPeg/releases/download/v1.2.8/PicoPeg-v1.2.8-macOS-arm64.dmg) · [Windows x64](https://github.com/ricardo0wu/PicoPeg/releases/download/v1.2.8/PicoPeg-v1.2.8-Windows-x64-Setup.exe) · [Windows ARM64](https://github.com/ricardo0wu/PicoPeg/releases/download/v1.2.8/PicoPeg-v1.2.8-Windows-arm64-Setup.exe) · [All downloads and checksums](#installation--usage)

![Half-width clothesline with wooden clips, four screenshots and a recording](docs/images/en/clothesline.png)

---

## Feature Highlights

### Screenshot Clothesline
Choose **Hang** after a region capture to clip a screenshot to the clothesline. The expanded rope spans half the width of its current display and resizes when you move it to another screen. When the cards overflow, scroll horizontally to browse them while both ends of the rope stay in place.

A gentle breeze sways the rope and cards every 5–6 seconds. Motion pauses while you hover over the shelf, drag cards, or collapse or hide the shelf. The rope stays still when macOS Reduce Motion is enabled.

Hover for a full-size preview, drag files into WeChat, Lark, Finder, and other apps, **Copy All**, or **Collect** everything to the Trash in one gesture. Move the shelf anywhere, right-click to hide it, or collapse it to a compact bar.

### Region Screen Recording
Start from the menu bar, **`⇧⌘6`**, or the region-capture toolbar. Draw a live semi-transparent selection with **window snapping**, toggle **system audio** and **microphone**, then record with a red border that is **100% mouse-transparent** inside the capture area. An external **Move Frame** handle repositions the capture region in real time (`SCStream.updateConfiguration`) without blocking clicks underneath. When you stop, the MP4 is **copied to the clipboard** (`⌘V` to paste) and **hung on the clothesline**; dismiss the completion toast by clicking outside.

### Region Capture 2.0, Quick Beautify, Pins & Presentation Mode 2.0
- **Region Capture 2.0**: Window snapping while selecting, **RGB/HEX** color picker, numbered callout bubbles, Gaussian blur, QR/barcode scanning, and one-click **Quick Beautify** export (rounded card on gradient wallpaper).
- **Pinned screenshots**: Offline **OCR** and non-destructive in-place secondary annotation on floating pins (double-click or right-click → Re-annotate).
- **Presentation Mode 2.0**: Laser pointer trail, key-stroke echo HUD, and multi-page whiteboard for longer demos.

---

## Core Workflow

1. **Annotate on Screen (`⌃A`)**: Draw arrows, boxes, circles, highlighter strokes, pixel mosaic, or frosted-glass text directly over any application window. Use the Select tool (`V`) or hold `Space` to reposition drawings and text at any time, and click the translucent `×` button at the top-right corner of the selection box for one-click deletion.
2. **Toggle Click-Through (`Esc`)**: Press `Esc` while annotating to switch immediately into **interactive click-through mode** so you can scroll, switch tabs, or click underlying apps; press `Esc` again to return to drawing mode.
3. **Adjustable Region Capture (`X` / `⌘S` / `⌃⇧X`)**: Dragging a selection keeps it editable—move the region by dragging inside it, refine edges with 8 resize handles, or nudge pixel-by-pixel with arrow keys. The floating capture toolbar includes **rectangle, circle, line, arrow, freehand pen, pixel mosaic (brush / rectangle block), text, undo**, **offline Chinese/English `OCR`**, **`↓` save PNG**, **`📌` pin floating screenshot in place**, and **`✓` (or Return / double-click selection) to copy to clipboard and finish**.
4. **Floating Pinned Screenshots**: Clicking **`📌`** on the capture toolbar pins the region directly in place on screen and copies it to the clipboard. Drag to reposition, scroll to zoom, hover near the bottom edge for a slim opacity slider, or click the top-right copy button; double-click a pin (or right-click → **Re-annotate**) to draw directly on it with a floating annotation toolbar and apply updates at full Retina resolution. Press `Esc` or `⌘W` to close a pin, and press `⌃⇧R` to restore the last 5 closed pins.

---

## Key Features

![PicoPeg guide to annotation, capture, pinning and the clothesline, with default keyboard shortcuts](docs/images/en/picopeg-shortcuts.png)

<details>
<summary>Earlier feature illustrations from ScreenMark</summary>

![ScreenMark screen annotation with floating capsule toolbar, arrows, frosted multiline text, and Esc click-through](docs/images/en/hero-annotation.png)

![Adjustable region capture HUD with 8-handle resize, true pixel mosaic redaction, and offline Vision OCR result panel](docs/images/en/region-capture-ocr.png)

![Floating pinned screenshot cards with scroll zoom badge, slim opacity slider, and secondary annotation](docs/images/en/pinned-screenshots.png)

![Presentation aids overview: Spotlight, Cursor Highlight with click ripple, Screen Magnifier loupe, and Standalone Whiteboard](docs/images/en/presentation-aids.png)

</details>

### Screen Annotation & Interactive Click-Through

- **Full Drawing Toolset**: Freehand pen (`F`, hold `Shift` for straight lines), highlighter (`H`), line (`L`), arrow (`A`), rectangle (`R`), circle (`C`, hold `Option` for translucent fill, `Shift` to lock 1:1 square/circle), **true pixel mosaic (`M`, brush by default, hold `Option` for rectangular mosaic blocks)**, inline frosted-glass text box (`T`, click existing text to edit in place, supports `Shift+Enter` multiline input and CJK IME composition), and stroke eraser (`E`).
- **Precision Selection & Editing**: Use the Select tool (`V`) or hold `Space` from any tool to move strokes and text; overlapping shapes prioritize the most recently drawn item, with forgiving edge hit-testing and arrow-key nudging. Click the translucent frosted-white `×` at the top-right corner of a selected item to delete it, or `⌘`-click / marquee-select for batch deletion.
- **Linked Stroke Width & Font Size**: Toolbar `-` / `+` buttons and `[` / `]` keys adjust both stroke width and text font size together, with live preview while typing or when text is selected.
- **Colors & Auto-Erase**: 5 customizable preset colors (`1`–`5`) plus random gradient colors (`6`). Optional auto-erase fade-out mode, with `Control` held during drawing to temporarily invert auto-erase for the current stroke.
- **One-Key Click-Through / Draw Toggle**: While annotating, press **`Esc`** to toggle freely between **interactive click-through mode** and **drawing mode** (also supports holding `Fn` for temporary click-through, Caps Lock, `⌃⌥I`, or the toolbar button).
- **Multi-Display Isolation & History**: Each display maintains its own canvas coordinate space and rendering, with Undo/Redo (`⌘Z` / `⌘⇧Z`) and Clear Canvas (`⌫`).

### Screenshots, Pixel Mosaic, Offline OCR & Pinned Windows
- **Full-Screen Capture (`S` / `⌃⇧S`)**: Copies the full screen including on-screen annotations directly to the clipboard (with optional auto-save to PNG).
- **Editable Region Capture (`X` / `⌘S` / `⌃⇧X`)**: Keeps the selection interactive after dragging—drag inside to pan or adjust via 8 corner/edge handles. The bottom HUD toolbar supports drawing shapes, arrows, mosaic, and text inside the selection, **offline Chinese/English Vision OCR (auto-copies full text and opens a floating panel for partial text selection)**, `↓` save PNG, `📌` pin in place, and `✓` (or Return / double-click) to copy and finish.

- **Pinned screenshots** support dragging, scrolling to zoom, and a bottom opacity slider. Double-click to re-annotate. Right-click and choose **Hang on Clothesline** or click the hanger button. The pin closes once the full-resolution PNG with applied annotations is on the shelf.
- **Organize the clothesline** by dragging an image or recording left or right. Cards move aside as you drag. Dropping saves the order for **Copy All** and future launches. Drag out to copy a file to another app. Press `Esc` to cancel a reorder or hide the focused shelf while keeping its files.

### Presentation Aids & Bilingual UI
- **Cursor Highlight (`⌃S`)**: Circular, squircle, or diamond halo with Always On / On Move / On Click modes, click ripple animation, and live resizing via `⌃-` / `⌃=`.
- **Spotlight (`⌃L`)**: Dims the entire screen while softly spotlighting the area around the cursor (circle / squircle / rectangle), with live resizing.
- **Screen Magnifier (`⌃Z`)**: Real-time magnification powered by `ScreenCaptureKit` that automatically excludes PicoPeg's own overlays (preventing infinite recursion), with configurable zoom level, shape, and size.
- **Standalone Whiteboard (`W` / `⌃⌥W`)**: Pure white, blackboard, warm paper, or custom background color with none / dot-grid / square-grid patterns, stored separately from desktop annotations.

### Floating Toolbar, Preferences & Bilingual Language Switching
- Draggable top floating control bar with 2-second delayed tooltips, plus a toolbar-free clean annotation mode (`⌃⌥A`).
- Press `/` anytime to open the in-app usage guide and keyboard shortcuts cheatsheet.
- **Native English & Simplified Chinese UI**: Automatically follows your macOS system language (`en` / `zh-Hans`), and lets you switch live at any time without restarting via **Menu Bar → Language / 语言** or **Preferences → General → App Language** (`Follow System` / `English` / `简体中文`).
- 5-tab Preferences window (General, Annotation, Cursor & Zoom, Whiteboard, and Shortcuts customization with conflict detection), featuring live `ScreenCaptureKit` permission status checks and a one-click reset for stale TCC permissions.

---

## Keyboard Shortcuts

### Global Shortcuts (Customizable in Preferences)

| Action | Default Shortcut |
| --- | --- |
| Start / Stop Screen Annotation | `⌃A` |
| Clean Annotation (Hide Floating Toolbar) | `⌃⌥A` |
| Toggle Interactive Click-Through Mode | `⌃⌥I` (or press `Esc` directly while annotating) |
| Toggle Whiteboard Canvas | `⌃⌥W` |
| Cursor Highlight / Spotlight / Screen Magnifier | `⌃S` / `⌃L` / `⌃Z` |
| Decrease / Increase Cursor & Lens Size | `⌃-` / `⌃=` |
| Full-Screen Capture / Region Capture | `⌃⇧S` / `⌃⇧X` |
| Region Screen Recording | `⇧⌘6` |
| Restore Recently Closed Pinned Screenshot | `⌃⇧R` |

Each press of `Esc` dismisses one layer, in order from the shortcuts guide to the magnifier, spotlight, and cursor highlight (including the laser pointer). Region selections, focused pins, text editors, and dialogs handle `Esc` first. Pressing `Esc` during a recording keeps the recording running.

### In-Annotation Shortcuts

| Shortcut | Action |
| --- | --- |
| `Esc` | Toggle **interactive click-through** and **drawing** once the shortcuts guide and presentation effects are closed |
| Hold `Fn` | Temporary interactive click-through to operate underlying windows |
| `V` / Hold `Space` | Select and drag any stroke or text (nudge with arrow keys) |
| `F` / `H` / `L` / `A` | Freehand Pen / Highlighter / Line / Arrow |
| `R` / `C` / `M` / `T` / `E` | Rectangle / Circle / Mosaic (`Option` for rectangle block) / Text / Eraser |
| `1` – `5` / `6` | Preset colors 1–5 / Random gradient color |
| `[` / `]` | Decrease / Increase stroke width and text font size |
| `S` / `X` (or `⌘S`) | Full-screen copy capture / Adjustable region capture |
| `W` / `/` | Toggle whiteboard / Open usage guide & shortcuts cheatsheet |
| `⌘A` / `⌘X` / `⌘C` / `⌘V` | Select all / cut / copy / paste text. Ctrl also works in place of ⌘. |
| `⌘⇧V` / `Ctrl+Shift+V` | Paste plain text |
| `⌘Z` / `⌘⇧Z` | Undo / redo text edits. `Ctrl+Z` / `Ctrl+Y` also work. |
| `⌘Z` / `⌘⇧Z` / `⌫` | Undo / Redo / Delete selection or clear canvas |

---

## Installation & Usage

### Option 1: Download PicoPeg v1.2.8

| Platform | Installer | ZIP |
| --- | --- | --- |
| macOS 14 or later · Apple silicon | [Download DMG](https://github.com/ricardo0wu/PicoPeg/releases/download/v1.2.8/PicoPeg-v1.2.8-macOS-arm64.dmg) | [Download ZIP](https://github.com/ricardo0wu/PicoPeg/releases/download/v1.2.8/PicoPeg-v1.2.8-macOS-arm64.zip) |
| Windows 10 22H2 / 11 · x64 | [Download Setup.exe](https://github.com/ricardo0wu/PicoPeg/releases/download/v1.2.8/PicoPeg-v1.2.8-Windows-x64-Setup.exe) | [Portable ZIP](https://github.com/ricardo0wu/PicoPeg/releases/download/v1.2.8/PicoPeg-v1.2.8-Windows-x64.zip) |
| Windows 11 · ARM64 | [Download Setup.exe](https://github.com/ricardo0wu/PicoPeg/releases/download/v1.2.8/PicoPeg-v1.2.8-Windows-arm64-Setup.exe) | [Portable ZIP](https://github.com/ricardo0wu/PicoPeg/releases/download/v1.2.8/PicoPeg-v1.2.8-Windows-arm64.zip) |

[SHA-256 checksums](https://github.com/ricardo0wu/PicoPeg/releases/download/v1.2.8/SHA256SUMS.txt) · [Release notes](https://github.com/ricardo0wu/PicoPeg/releases/tag/v1.2.8) · [Windows guide](windows/docs/README.md) · [Code signing policy](windows/docs/CODE_SIGNING.md)

**Windows v1.2.8** runs natively on Windows 11 ARM64, including Parallels on Apple silicon. Choose x64 for Intel and AMD PCs. This update reduces repeated rendering during annotation, keeps closed pins recoverable with less memory and reuses thumbnails when you reorder captures. [See the Windows interface](windows/docs/README.md#interface)

**Upgrading from ScreenMark** · Quit the old app before opening PicoPeg. Your preferences, saved capture locations, and clothesline files stay in place. New captures and recordings use the PicoPeg name. If you launch at login, disable that option in the old app and enable it again in PicoPeg.

- **Mac** · Open the DMG or extract the ZIP and drag `PicoPeg.app` to Applications. The app uses an ad-hoc signature and has no Apple notarization. macOS may show a warning on first launch. Check the download source and checksum before opening the app. Intel Mac users can build from source.
- **Windows** · Run the installer or extract the entire ZIP and open `PicoPeg.exe`. Windows may warn about the unsigned publisher. Recording requires the [Microsoft Visual C++ x64 runtime](https://aka.ms/vc14/vc_redist.x64.exe), .NET Framework 4.8 and Media Foundation.

### Option 2: Build from Source

Requirements: **macOS 14.0+** and **Swift 6.0+** (Xcode 16+ or Swift Toolchain).

```bash
# Clone the repository
git clone https://github.com/ricardo0wu/PicoPeg.git
cd PicoPeg

# Run unit tests, localization parity tests & offscreen rendering tests
swift test

# Build Release binary and package PicoPeg.app
chmod +x scripts/package-app.sh
./scripts/package-app.sh

# Launch the app
open build/PicoPeg.app
```

---

## macOS Permissions

- **Screen Recording**: Required for **full-screen / region screenshots** and real-time capture in the **Screen Magnifier**.
- **Accessibility (Optional)**: Used to detect mouse click ripples and temporary click-through via `Fn` / `Caps Lock` while other apps are in the foreground.
- If Screen Recording permissions become stale after rebuilding and replacing the app, open **Preferences → General** from the menu bar and use the built-in reset permissions & relaunch button.

---

## Project Structure

```text
PicoPeg/
├── Package.swift                 # Swift Package manifest (macOS 14+ / Swift 6 / defaultLocalization: en)
├── Sources/
│   ├── ScreenMarkCore/           # AppKit-free core engine (independently unit-testable)
│   │   ├── Geometry/             # Shape geometry, snapping, and hit-testing
│   │   ├── Localization/         # Thread-safe bilingual L10n engine & AppLanguage model
│   │   ├── Models/               # Annotation models, colors, shortcuts, and settings
│   │   ├── Rendering/            # CoreGraphics offscreen and real-time renderer
│   │   ├── Resources/            # en.lproj & zh-Hans.lproj Localizable.strings tables
│   │   └── State/                # Document undo stack and presentation state machine
│   └── ScreenMarkApp/            # Native macOS application layer
│       ├── App/                  # AppDelegate, AppController, and menu bar controller
│       ├── Overlays/             # Multi-display canvases, floating toolbar, pins, region capture, OCR & cheatsheet panels
│       ├── Preferences/          # 5-tab SwiftUI Preferences UI
│       └── Services/             # Carbon global hotkeys, screenshots, OCR, magnifier, mouse tracking & permissions
├── Tests/ScreenMarkCoreTests/    # Core geometry, state, localization parity, and offscreen rendering tests
├── docs/images/                  # Bilingual Retina product showcase screenshots (en/ & zh/)
└── scripts/
    ├── generate-icon.swift           # Programmatic app icon generator
    ├── package-app.sh                # Build, codesign, localize, and bundle PicoPeg.app (--universal, --self-check-ui)
    ├── create-dmg.sh                 # DMG packaging for releases
    ├── notarize-app.sh               # Apple notarization + stapling (requires NOTARY_* env vars)
    ├── generate-appcast.sh           # Sparkle 2 placeholder appcast stub
    └── generate-readme-showcase.sh   # Regenerate EN/zh README UI showcase PNGs
```

### Regenerating README showcase images

After building the app bundle, run:

```bash
./scripts/generate-readme-showcase.sh
```

This drives `--self-check-ui` and writes PNGs under `build/selfcheck-readme/` for copy into `docs/images/en` and `docs/images/zh`.

---

## License

This project is licensed under the [MIT License](LICENSE).
