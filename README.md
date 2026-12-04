# Display Selector

**Less multi-monitor clutter. Only the screens you choose.**

[![Build Windows app](https://github.com/vikaswarbeast-cmyk/display-selector/actions/workflows/build.yml/badge.svg)](https://github.com/vikaswarbeast-cmyk/display-selector/actions/workflows/build.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Windows x64](https://img.shields.io/badge/Windows-x64-0078D4.svg)](https://github.com/vikaswarbeast-cmyk/display-selector/releases/latest)

Display Selector is a small Windows utility for switching between a desk setup, a gaming TV and a Moonlight virtual screen. Check the displays you want to use, choose the main screen and apply. Unchecked displays are disconnected in Windows, so your desktop has fewer places for windows to get lost.

**[Download the Windows app](https://github.com/vikaswarbeast-cmyk/display-selector/releases/latest)** · [Report an issue](https://github.com/vikaswarbeast-cmyk/display-selector/issues)

![Choose your screens: PC monitors, TV, or virtual display](docs/display-selector.svg)

## What it does

- **Checkbox control:** activate exactly the screens you select. Multiple checked screens use an extended desktop.
- **Independent display settings:** every screen has separate resolution and editable refresh-rate controls. Pick a reported rate or type a whole-number Hz value; Windows validates it when you apply.
- **Your own presets:** configure PC monitors, TV-only and iPad/virtual-display presets for your hardware, main-screen choice, resolution and refresh rate.
- **TV gaming:** switch to the TV alone, then open your game there. Supported resolution and refresh rate depend on your TV, GPU and cable.
- **Moonlight mode:** switch to an existing virtual display and optionally restore your previous physical layout when the stream ends.
- **Timed undo:** physical-screen changes revert after 25 seconds unless kept. Virtual-only changes allow 90 seconds to connect Moonlight and confirm. Recovery runs separately from the interface.
- **Quick access:** desktop shortcut, notification-tray menu and Ctrl+Alt+1/2/3 presets. You can pin the executable to the Windows taskbar.
- **Portable and local:** no account, telemetry or network service. Display preferences and recovery snapshots stay in your Windows user profile.

## Get started

1. Download and extract **Display-Selector-Windows-x64.zip** from [Releases](https://github.com/vikaswarbeast-cmyk/display-selector/releases/latest).
2. Run **Display Selector.exe**. To create desktop and Start menu shortcuts, run the included `install.ps1` with PowerShell. Installation is per user and does not need administrator rights.
3. Check the screens you want, select the main screen, and click **Apply selected screens**. Click **Keep these screens** if the picture looks right.

To configure presets, set the checkboxes and modes, click **Save preset…**, and choose **PC monitors**, **TV only**, or **iPad only**. Saving a preset does not change the current display layout. If a preset cannot recognize your TV or virtual display automatically, configure it this way once.

Each resolution menu has its own refresh-rate list for that screen. Active screens use driver-reported modes; inactive screens use their EDID/DisplayID detailed timings and locally cached driver modes. Changing one screen's Hz does not change another's. Editable rates are not limited to a fixed 60/120 Hz list or a 240 Hz ceiling. An advertised or typed rate still has to pass Windows validation for the connected GPU, cable and selected resolution.

For the recognized LG desk setup, the default PC preset uses the 32-inch screen as main at 2560×1440 / 165 Hz and the 24-inch screen extended at 1920×1080 / 144 Hz. Saved presets can override these settings.

For iPad/Moonlight: select the virtual screen, apply, connect Moonlight to the host's Desktop, and choose **Keep these screens** from the stream before the countdown expires. Sunshine must already be configured to capture the active screen. This app does not install a virtual display driver or change Sunshine's configuration.

## Shortcuts and recovery

| Shortcut | Action |
| --- | --- |
| Ctrl+Alt+1 | Apply the PC monitor preset |
| Ctrl+Alt+2 | Apply the TV preset |
| Ctrl+Alt+3 | Apply the virtual-display preset |
| `Display Selector.exe --pc` | Open or apply the PC preset |
| `Display Selector.exe --tv` | Open or apply the TV preset |
| `Display Selector.exe --ipad` | Open or apply the virtual-display preset |

Hotkeys work while the app runs. Closing the window keeps it in the notification tray; use the tray menu to reopen it or exit. The installer also creates a **Restore PC Screens** desktop shortcut.

The app rejects an empty selection and validates layouts before switching. If a mode cannot be applied, it attempts to restore the previous layout. If a previous screen has been unplugged, recovery tries available physical screens. A disconnected cable or powered-off display still needs to be reconnected or turned on.

**Return to previous screens when Moonlight disconnects** applies to virtual-only mode. It waits for a streaming session before acting; a later manual selection cancels the earlier return action. It recognizes the usual Foundation Sunshine and Sunshine installation log locations. For a custom location, set the `DISPLAY_SELECTOR_SUNSHINE_LOG` environment variable before starting the app.

## Compatibility and current limits

- Windows x64 with .NET Framework 4.8 and a WDDM display driver. Developed and tested on Windows 11 with an NVIDIA GPU, two LG monitors, an HDMI TV and an MTT virtual display.
- A TV-only 2560×1440 / 120 Hz switch and independent recovery were tested on that setup. All 15 combinations of its four displays passed Windows layout validation. Other hardware and complete Moonlight client workflows need broader testing.
- Screens are arranged as an extended desktop, main screen first, in landscape. Custom spatial layouts, cloning and HDR configuration are not yet supported.
- The app selects screens; it does not repair HDMI cables, override bandwidth limits or raise a game's frame rate. Some games need to be reopened after changing displays.
- Use the local console session or a desktop streaming session. Traditional Windows Remote Desktop display management is not supported.
- Presets use local display identities. If you move a display to a different GPU port, refresh and save its preset again.

## Build from source

```powershell
.\build.ps1
```

The build uses the Windows .NET Framework x64 compiler and framework assemblies. No NuGet packages are required. The output is `Display Selector.exe`.

To run checks that do not change displays:

```powershell
Start-Process '.\Display Selector.exe' -ArgumentList '--logic-test logic-test.txt' -Wait
Start-Process '.\Display Selector.exe' -ArgumentList '--self-test self-test.txt' -Wait
```

The first command checks generic preset selection, serialization, session parsing, native structure sizes, high-refresh EDID/DisplayID timing parsing and independent refresh lists. The second requires an interactive Windows desktop and validates available display combinations without applying them. GitHub Actions builds the app and runs the hardware-independent checks.

## Privacy and contributing

Preferences, monitor identities, logs and recovery files are stored locally under `%LOCALAPPDATA%\Display Selector`; they are excluded from this repository and release ZIP. This repository includes source code, documentation and a build workflow.

Have a multi-screen issue this could solve? Open an issue with your Windows version, GPU, display arrangement, expected result and actual result. Improvements for more virtual display drivers, configurable spatial layouts and additional hardware testing are welcome.

## How switching works

The app queries Windows display paths, validates a supplied layout, and enables only its selected paths through [`QueryDisplayConfig`](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-querydisplayconfig) and [`SetDisplayConfig`](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setdisplayconfig). A separate process retains the previous layout until you confirm the change.

MIT licensed. See [LICENSE](LICENSE).
