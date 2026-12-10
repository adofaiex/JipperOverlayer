# JipperOverlayer
![C#](https://img.shields.io/badge/Lang-C%23-c9c8e4?logo=csharp)
![Visual Studio 2022](https://img.shields.io/badge/IDE-Visual%20Studio%202022-5C2D91?logo=visualstudio&logoColor=white)
[![Downloads](https://img.shields.io/github/downloads/2228293026/JipperOverlayer/total)](https://github.com/2228293026/JipperOverlayer/releases/latest)
[![Build](https://github.com/2228293026/JipperOverlayer/actions/workflows/build.yml/badge.svg)](https://github.com/2228293026/JipperOverlayer/actions/workflows/build.yml)

An in-game overlay mod for **A Dance of Fire and Ice (ADOFAI)** that displays progress, accuracy, BPM, combo, judgement, and more. Supports both **Unity Mod Manager** and **MelonLoader**.

## Features

- **Configuration Profiles** — Create defaults, duplicate, rename, save and switch complete overlay setups (settings, colors, labels, templates, animations and custom rows). The settings panel's **Configuration profiles / 多配置** section saves outgoing edits before switching and restores the active profile on restart.

### Configuration profiles

Open **Configuration profiles / 多配置** in the mod settings. Enter a unique name to create a fresh default profile, duplicate the current setup, or rename it. New and duplicated profiles do not switch automatically: choose **Switch / 切换** beside the target. Save with **Save current / 保存当前配置**; switching also saves outgoing edits. To delete a profile, first switch away from it and enable the deletion confirmation.

After UMM has loaded the mod, press **F7** while it is disabled to open the profile manager. With MelonLoader, use the normal settings window.

The existing setup is imported as `Default`. After profiles are saved, `Profiles.json` in the mod directory is authoritative, with an atomic `.bak` backup; `Settings.json`, `colors.json` and `labels.json` remain compatibility mirrors, not the files to edit for profile changes. Back up `Profiles.json` and its `.bak` together. An unreadable primary falls back to the backup; if both are invalid, the mod keeps those files and uses the legacy setup with profile operations disabled. Limits: 32 profiles, 64 characters per name, 16 MiB per catalog. Shared installed fonts, play-count records and approved game JS patches are not duplicated. Game JS patch drafts are part of each setup, but approval/activation remain global and switching never approves drafts. The approved batch retains its writable Tag names. A particular Tag's output is visible only in profiles that define that Tag for game patches.

After adding a Tag for game scripts, use **Apply patches** to include the new writable name in the approved batch.

Profile persistence regression checks run with `dotnet run --project tools/ConfigurationProfilesTest -c Release`. Unity rendering and switching during actual play still require in-game acceptance.

### Overlay features

- **Real-time Overlay** — Progress, Accuracy, XAccuracy, Music/Map Time, Checkpoints, Best Record
- **BPM Display** — Tile BPM, Current BPM, KPS, with pseudo-BPM detection
- **Combo Counter** — Animated combo display with color gradients
- **Judgement Display** — Hit margin breakdown (Miss, Bad, Good, Perfect, etc.)
- **XScore & Potential Values** — Native XScore (r149+), per-player values, and predicted final Accuracy/XAccuracy/XScore
- **Timing Modes** — Latest hit offset, rolling average, or both; judgement-window readouts in ms
- **Timing Scale** — Current timing scale percentage
- **Attempt Tracker** — Per-map attempt count with persistent storage
- **Progress Bar** — Visual progress indicator
- **Extended Overlay** — Extended overlay with FPS, State, Death count, Start position, Timing analysis, Debug text hiding
- **Co-op Support** — Per-player display for multiplayer
- **Tag Templates** — Rewrite every readout as a free-form template over 129 built-in tags (`{Progress:0.00}`, `{MarginCombo(XP)}`, gradient colour via `{ColorRange(...)}`, smoothed values via `{EasedValue(...)}`); game values freeze outside a level instead of flashing 0; searchable in-panel tag reference with one-click copy and ready-made examples
- **Custom Text Lines** — Add as many extra overlay lines as you want: flow with the main column or free-position anywhere, per-line font size, alignment, style, and independent shadow/outline
- **Text Effects** — Global shadow (TMP Underlay) and outline with toggles, RGBA color pickers, Width/Softness sliders
- **Per-Section Fonts** — Independent font and font-size per overlay slot (Main, BPM, Judgement, Combo, Timing, Attempt)
- **UI Patch Toggles** — Independent switches for Beta watermark, level name position, auto text reposition
- **Color Editor** — Interactive gradient editor for all overlay colors
- **XPerfect Integration** — Optional enhanced perfect display via [XPerfect](https://github.com/8100print/XPerfect)
- **Diagnostics & Font Rescan** — Inspect the detected game API, loader, XPerfect, fonts, and overlay state; copy the report to the clipboard, and rescan `CustomFonts` without restarting

> Install **one** loader variant per game folder (UMM or MelonLoader), not both. They use the same Harmony id and separate mod folders, so installing both can cause duplicate patches and split settings/statistics.

## Tag Templates & Custom Text

- **Conditional text**: `{If(IsPaused, "Paused", "Combo {Combo}")}` or `{If(Combo >= 100, "Milestone!", "")}`. Supports `!`, `==`, `!=`, `<`, `<=`, `>`, `>=`; for text comparison use quotes, e.g. `{If(State == "Waiting", "Ready", "")}` (state text follows the game language). Only the selected branch is evaluated.
- **Triggered animation**: `<size={Pulse(Combo >= 100,108,140,300,OutExpo):0.##}>{Combo}</size>` pulses from 140 back to 108 over 300 ms. The first observation sets the baseline; a later false-to-true transition triggers one pulse, and a false condition rearms it. State is independent per row and co-op player.
- **Custom JavaScript**: in **Custom tags**, add a named entry, mark it **JS**, and enter an expression such as `tag("Combo") >= 100 ? "Milestone!" : ""`. Reference it as `{YourTag}`. JavaScript is opt-in and can only read built-in tag values and return a primitive, with execution limits; disabled or failed scripts leave the placeholder visible.

JS tag safety limits: 4,096 source/result characters, 4,096 array-like entries, and 16,384 characters per guarded native intermediate string. Guarded joins, padding, replacement, raw strings and JSON reserve space before growing their buffers; they also poll the existing 1 MiB evaluation allocation budget. Regular expressions use a conservative subset: at most 128 pattern characters, 127 input characters, one capture and two quantifiers; nested/quantified groups, alternation, counted repeats, lookarounds, backreferences, Unicode property escapes and the `d` flag are unavailable. Dynamic RegExp arguments are coerced once and checked before compilation; subclassing and `compile()` are disabled. Unsupported/oversized operations reject the script instead of constructing the full expanded result. These in-process guards are not an OS-level memory sandbox; framework initialization and Unity/Mono behavior need separate validation.

To check the built main DLL and its embedded runtime from a fresh PowerShell process after building Release: `pwsh -NoProfile -File tools/TemplateEngineTest/VerifyBuiltScriptRuntime.ps1`. The source-linked budget, ordering and compatibility regressions run with `dotnet run --project tools/TemplateEngineTest -c Release`.

Font ownership, repeated scans, failed loads and deferred destruction are checked with `dotnet run --project tools/FontLifecycleTest -c Release`. This test links the production font manager and asset loader but uses Unity/TMP boundary stubs; it does not measure resources in a running game.

### Text mesh animation graphs

Add a Custom Text Line, for example `Combo <anim=count>{Combo}</anim>`, then create a graph for that row in **Text animation nodes**. Add **Trigger → Tween → Output**; click an output port then an input port to connect them. Choose **Condition**, tag `Combo`, comparison `GreaterOrEqual`, and value `100`; set the tween to **Scale**, `1.4 → 1` in `0.3` seconds, and set the Output span to `count`. The number animates without reflowing adjacent text. An empty output span targets the whole row. Delay and branching allow sequential and parallel clips. Preview can play the enabled graph on the visible row; use the loader’s save action to persist the graph.

### Advanced JS game patches

This separate, local-only panel defaults to disabled. Enter the exact managed signature, e.g. `SomeGameType::Method(System.Int32)`, then enable and apply explicitly once. Startup restores only the last successfully applied snapshot from `GameScriptPatches.json`, never pending edits in `Settings.json`. Turning the feature off persists immediately; unchecking or removing an entry withdraws only that entry; other applied entries continue to run. Missing or invalid targets are reported without trying alternative methods. Prefix: `getArg(i)`, `setArg(i, value)`, `skip()` for void or `skip(value)` for a return value. Postfix: `getArg(i)`, `ranOriginal()`, `getResult()`, `setResult(value)`. Both phases can call `argCount()`. Only by-value primitives and primitive/void results on managed methods in the game assembly are supported. Scripts do not get filesystem, network, or CLR access. Do not use behavior-changing patches for ranked or shared play. Disabling removes this feature’s Harmony patches without removing other owners’ patches.

Every readout (progress, accuracy, judgement, ...) accepts a **template** that replaces its whole line, and any number of extra lines can be added under **Custom Text Lines** (stacked after the main column, or free-positioned anywhere on screen).

Tag data continues updating when its corresponding built-in row is hidden. Ordinary template values refresh at about 10 Hz; the built-in FPS row keeps its configured FPS refresh interval. Animation effects refresh every frame. In custom rows, `{Fps(1000)}` holds a one-second window average when a slower FPS readout is wanted. Custom stacks reflow after text evaluation, skip hidden rows, and use either preferred or configured fixed heights. `{MaxPossibleCombo}` extends the current streak with remaining streak-counting floors: midspins are excluded and automatic floors follow the auto-combo setting. A broken earlier streak does not inflate it.

Syntax: `{Tag}` - `{Tag:0.00}` for decimal places - `{Tag(1)}` for the co-op player index - `{{` / `}}` for literal braces. The settings panel (`Text Templates`) lists all 129 built-in tags grouped by category with localized (English / 한국어 / 中文) descriptions, a search box, and click-to-copy names, plus ready-made example templates. `If` and `Pulse` are template nodes listed separately.

Example - a progress line that fades from red to green and glides between updates:

```
<color=#{ColorRange(Progress,0,100,FF0000,00FF00,OutExpo)}>{EasedValue(Progress,2):0.0}%</color>
```

Game-value tags are gated by playback state: while a level is not loaded (menu/results/transition) or the game is paused they keep their last good value instead of flashing `0`; `{Fps}`, `{Title}`, `{Artist}` and the `{Is*}` booleans keep updating everywhere.

## Settings UI Languages

## Settings UI Languages

- English
- 한국어 (Korean)
- 中文 (Chinese)

## Installation

### Unity Mod Manager
1. Install [Unity Mod Manager (UMM)](https://www.nexusmods.com/site/mods/21)
2. Download the **UMM** variant from [Releases](https://github.com/2228293026/JipperOverlayer/releases)
3. Install the mod via UMM, or extract the zip to `ADOFAI/Mods/JipperOverlayer/`

### MelonLoader
1. Install [MelonLoader](https://melonwiki.xyz/)
2. Download the **MelonLoader** variant from [Releases](https://github.com/2228293026/JipperOverlayer/releases)
3. Extract to `ADOFAI/Mods/JipperOverlayer-melon/`
4. Press **F7** in-game to open settings (rebindable)

## Manual Installation

### UMM variant
```
ADOFAI/Mods/JipperOverlayer/
├── Info.json
├── JipperOverlayer.dll
├── JipperOverlayer.Loader.UMM.dll
```

### MelonLoader variant
```
ADOFAI/Mods/JipperOverlayer-melon/
├── JipperOverlayer.dll
├── JipperOverlayer.Loader.Melon.dll
```

> **No asset files ship with the package.** The default font is embedded in `JipperOverlayer.dll`
> and self-extracts to `assets/MAPLESTORY_OTF_BOLD.OTF` on first run — only when that file is
> missing, so a font you replace yourself is never overwritten. The progress bar is built in code.

## Local data

Runtime data is kept beside the loader DLL in the mod folder:

- `Settings.json` — main settings and display order
- `labels.json` / `colors.json` — custom labels and color gradients
- `CustomFonts/` — optional `.ttf` / `.otf` files (use **Rescan Fonts** in settings)
- `Plays.dat` — local attempt/best statistics (with a `.bak` backup)

The settings panel can copy a diagnostics report (detected API, loader, XPerfect, font and overlay state) to the clipboard when reporting a problem.

## Requirements

- A Dance of Fire and Ice (Steam version)
- One of: Unity Mod Manager 0.22.14+ **or** MelonLoader
- Supports game versions v136 and v141+ (the v136 path is best-effort; CI currently verifies the r148 and r150 API shapes)

## Build from Source

### Prerequisites

- Visual Studio 2022+ with .NET Framework 4.8.1 SDK
- Steam installation of ADOFAI (for reference DLLs in `Libs/`)

> **Note:** `Libs/` is `.gitignore`d. Run `cp -r "$ADOFAI/A Dance of Fire and Ice_Data/Managed/"* Libs/` to populate it from your game installation (requires one-time setup).

> The default font lives at `JipperOverlayer/assets/MAPLESTORY_OTF_BOLD.OTF` and is embedded into the DLL at compile time — no packing step, and no Unity editor project is involved.

### Build

```bash
# Solution (core + both loaders)
msbuild -restore -p:Configuration=Release

# Or individual projects
msbuild JipperOverlayer/JipperOverlayer.csproj -restore -p:Configuration=Release
msbuild JipperOverlayer.Loader.UMM/JipperOverlayer.Loader.UMM.csproj -restore -p:Configuration=Release
msbuild JipperOverlayer.Loader.Melon/JipperOverlayer.Loader.Melon.csproj -restore -p:Configuration=Release
```

Compiled outputs:
- `JipperOverlayer/bin/Release/JipperOverlayer.dll`
- `JipperOverlayer.Loader.UMM/bin/Release/JipperOverlayer.Loader.UMM.dll`
- `JipperOverlayer.Loader.Melon/bin/Release/JipperOverlayer.Loader.Melon.dll`

## CI/CD

This project uses GitHub Actions for automated builds:

| Trigger | Action |
|---------|--------|
| Push to `master` | Build + package artifact |
| Pull request to `master` | Build verification |
| Tag `v*.*.*` | Build + package + GitHub Release |
| Tag containing `-` (e.g. `v1.0.0-pre1`) | Prerelease |

## License

- **MIT License** — see [LICENSE](./LICENSE).

