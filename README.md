# ALL-RPC (RPC-ALL)

A Windows WPF app that tracks the active window and updates Discord Rich Presence with the application name, window title, and an image when available. Closing the window keeps the app running in the system tray.

## Build

Install the .NET 10 SDK for Windows. From the repository root, run

```powershell
dotnet build RPC-ALL.csproj -c Release
dotnet run --project RPC-ALL.csproj
```

To publish a self-contained Windows x64 executable, run

```powershell
dotnet publish RPC-ALL.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:IncludeAllContentForSelfExtract=true
```

The executable is in `bin/Release/net10.0-windows/win-x64/publish/`.

## Usage

1. Start the Discord desktop app and enable activity sharing.
2. Create an application in the [Discord Developer Portal](https://discord.com/developers/applications).
3. Enter its Application ID in RPC-ALL settings.
4. Switch to the desired window. Use × to hide RPC-ALL in the tray. To quit, open the tray icon menu and select Exit.

YouTube thumbnails are selected from the video URL when the browser exposes it through Windows UI Automation. Websites and known applications use domain icons from Google S2 Favicon. The domain is sent to Google and the image URL to Discord. Settings let you disable images or window titles and specify a fallback Discord asset key or public HTTPS URL.
