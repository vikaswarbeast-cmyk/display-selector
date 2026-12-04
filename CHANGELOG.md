# Changelog

## 1.1.0 — 2026-12-04

- Replace the short combined mode menu with separate resolution and editable Hz controls for every screen.
- Enumerate active displays' driver modes and retain them per screen for use while inactive.
- Read inactive monitors' EDID, CTA detailed timings and DisplayID Type I/VII timings, including 165 Hz and 144 Hz modes.
- Remove the fixed 240 Hz application limit. Windows still validates requested modes.
- Update the recognized LG desk defaults to 32-inch main at 1440p/165 Hz and 24-inch extended at 1080p/144 Hz.
- Add regression checks for high-refresh timing parsing, independent rate lists and malformed monitor data.

## 1.0.0 — 2026-12-04

- Choose exactly which Windows displays stay active using checkboxes.
- Extend selected screens and choose the main screen.
- Save PC, TV and iPad/virtual-display presets for your own hardware.
- Select resolution and refresh rate per screen.
- Automatically undo unconfirmed changes through a separate recovery process.
- Optionally restore previous physical screens after a Sunshine/Moonlight session ends.
- Access presets through the tray menu, command line or Ctrl+Alt+1/2/3.
- Include a portable Windows x64 build, per-user shortcut installer and automated build checks.
