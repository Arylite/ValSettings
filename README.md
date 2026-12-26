# ValSettings

Copy your VALORANT settings from one account to another, and from one PC to another.

- Crosshairs, mouse, key bindings, audio and video, all or just the ones you pick
- Share as a file or a code
- Automatic backups
- Works with your Riot Client session, nothing to sign up for

## Install

1. Install the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0).
2. Download `ValSettings.exe` from the [latest release](https://github.com/Arylite/ValSettings/releases/latest) and run it.

## Use

Sign in to the Riot Client, choose **From** and **To**, tick the settings, then **Apply**.

## Build

```powershell
dotnet test ValSettings.slnx
```

```powershell
dotnet publish src/ValSettings.App -r win-x64 -o publish
```
