# Changelog

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project follows [Semantic Versioning](https://semver.org/).

## [Unreleased]
### Fixed
- Light and dark themes now switch completely, follow the Windows accent color and match the title bar
### Added
- Mute notifications from the tray for 30 minutes, 1 hour, 2 hours or until resumed; timers keep running

## [1.3.0] - 2026-12-24
### Added
- One-time reminders: they fire on a chosen date and time and then delete themselves (after confirmation, if required)
- "One-time" badge on the card and matching notes in the history

### Changed
- Importing a backup leaves out one-time reminders whose date has already passed

## [1.2.1] - 2026-12-22
### Changed
- Built-in sounds are now embedded in `ReMinder.exe`, so no `Assets` folder is needed next to it

## [1.2.0] - 2026-12-21
### Added
- Built-in sound library: pick the Windows sound, silence, an included sound or your own `.wav` file for each reminder
- Backup export and import (`.json`) in Settings, with *Merge* and *Replace all* modes and an optional restore of language and theme
- Recent reminder history (last 100 events) with type filters and a clear button

### Changed
- Release downloads are now `.zip` archives containing `ReMinder.exe` and its `Assets/Sounds` folder
- Spanish interface reworded to sound more natural: "aviso" instead of "disparo", "Configuración" instead of "Ajustes", clearer recurrence and missed-reminder texts

### Fixed
- Icon buttons are now readable in the dark theme

## [1.1.0] - 2026-12-18
### Added
- Settings window: language, theme, start with Windows, data folder, version, manual save and reload
- English and Spanish interface, switched live and remembered in `settings.json`
- Light, dark and system themes
- Dashboard filters and sorting, clearer card states and a tray indicator for pending confirmations
- Reminder editor: standard quick presets, live schedule preview with next trigger time, inline validation and large time spinners

### Changed
- The start with Windows switch moved from the main header to Settings

### Fixed
- The scheduler keeps running if a tick fails unexpectedly
- The image picker no longer offers .ico files, which toast notifications cannot display

## [1.0.0] - 2026-12-17
### Added
- Hourly, daily, interval and weekly (every *N* weeks) reminders, with an optional start date and time
- Reminder cards with a live countdown, and an editor to create, edit, enable, disable and delete reminders
- Manual confirmation before a timer restarts
- Policy for reminders missed while the PC was off: trigger immediately or skip
- Windows toast notifications with confirm and snooze actions, custom image, `.wav` sound and launch URI
- System tray icon that keeps reminders running after the window is closed
- Start with Windows option and single-instance behavior
- Automatic local storage with atomic writes
- Self-contained and framework-dependent Windows x64 executables