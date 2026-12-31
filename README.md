# ReMinder

[Español](README.es.md)

A lightweight Windows desktop reminder app, inspired by the Windows Clock app. Built with C#, .NET 10 and WPF.

## Features
- **Hourly** at a given minute (e.g. every hour at :39)
- **Daily** at a fixed time
- **Interval** in hours and minutes
- **Weekly** or every *N* weeks, on a chosen day and time
- **One-time** reminders that delete themselves after firing (or after you confirm them)
- **Optional start date and time** (`StartAt`); it anchors the weekly cycle
- **Manual confirmation:** the timer waits until you confirm
- **Toast notifications** with *Confirm & Restart*, *Snooze 10 min*, custom image, `.wav` sound and launch URI
- **System tray:** closing the window keeps reminders running
- **Mute:** silence alerts for a while or until you resume them; timers keep running
- **Settings:** English or Spanish (applied live) and light, dark or system theme
- **Start with Windows**, single instance, and a policy for reminders missed while the PC was off
- **Backup:** export reminders and preferences to a `.json` file and import them back, merging or replacing

## Screenshots
![Dashboard with reminder cards](docs/images/dashboard.png)

![Reminder editor](docs/images/editor.png)

![Windows toast notification](docs/images/toast-notification.png)

![Recent reminder history](docs/images/history.png)

![Settings and backup options](docs/images/settings-backup.png)

## Requirements
- Windows 10 (version 1809 or later) or Windows 11
- .NET 10 SDK to build. See Downloads for runtime requirements.

## Build and run
```powershell
git clone <repository-url>
cd <repository-folder>
dotnet run --project src/ReMinder/ReMinder.csproj
```

## Downloads
Each release includes two Windows x64 archives (`.zip`), each containing `ReMinder.exe`. Extract it anywhere and run it:
- `self-contained`: larger, runs without installing .NET.
- `framework-dependent`: smaller, requires the .NET 10 Desktop Runtime (x64).

## Publish
Self-contained (for the framework-dependent build, use `--self-contained false` and remove `EnableCompressionInSingleFile`):
```powershell
dotnet publish src/ReMinder/ReMinder.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o publish
```

## Data
Reminders and state are saved in `%LocalAppData%\ReMinder\`.

## Contributing
See [CONTRIBUTING.md](CONTRIBUTING.md) and [CHANGELOG.md](CHANGELOG.md).

## License
[MIT](LICENSE)