# Dual Monitor Tools

**Independent fork of [Dual Monitor Tools 2.13](https://dualmonitortool.sourceforge.net/) by Gerald Evans and contributors.** This repository is maintained by [@htmyname](https://github.com/htmyname) and is unaffiliated with the upstream project. The original source and releases are available on [SourceForge](https://sourceforge.net/projects/dualmonitortool/).

Dual Monitor Tools is a collection of Windows utilities for moving the cursor and windows between monitors, creating shortcuts, taking snapshots and managing wallpapers.

## Changes in this fork

Modified by @htmyname on 2026-12-22. See the [change log](CHANGES.txt) for details.

- **2.13.1** adds a configurable delay before cursor restrictions resume, reorganises the WinForms settings window and loads pages on demand.
- **2.13.2** fixes overlapping labels, black backgrounds and unnecessary scroll bars when resizing the settings window.
- **2.13.3** routes Windows notification banners by app and monitor.

![Cursor settings with the primary area delay enabled](docs/cursor.png)

## Cursor delay

Open **Cursor → Sticky**, enable **Delay locking when returning to primary working area** and choose 1–300 seconds. The default is 10 seconds.

In Sticky or Locked mode, returning from another display starts a period of free movement. Leaving the primary area cancels the countdown. Each return starts a new one. The existing keyboard and mouse exceptions remain available under **Free movement exceptions**. Free mode stays unrestricted.

## Windows notifications

In **General → Notifications**, enable **Move Windows notifications**. Choose one of nine positions and use **Margins** for additional spacing from the edges. Values are scaled for the target display. Click **Show test notification** to check your layout.

1. **Follow the sending app’s window** uses the frontmost visible window DMT can match. Turn it off to use fixed destinations even while apps are open.
2. **App defaults** assigns a monitor when the app is minimized, in the tray or unmatched. Choose a recent sender or type its exact display name. If it differs from the executable, enter the optional process name to help DMT match the window. Select **Save app default**.
3. **Default monitor** starts on the primary monitor. You can choose another display or the monitor under the cursor. If a display is disconnected, DMT falls back to the next available choice, ending with the primary monitor.

This optional feature uses Windows events and UI Automation. DMT reads the sender label, keeps the 12 most recent senders in memory and saves only explicit rules and preferences. Apps with identical labels share a rule. Windows may group simultaneous banners in one window, so they move together. Custom app pop-ups are outside its scope. Tested on Windows 11. Shell updates can affect detection. No Windhawk installation is required.

## Build on Windows

Use a Windows developer shell with MSBuild, NuGet CLI, the .NET Framework 4.0 Client Profile and 4.5 reference assemblies, and PowerShell 7. The tests target .NET Framework 4.5. Run these commands from the repository root.

```powershell
nuget restore DMT\DMT.sln
msbuild DMT\DMT.sln /t:Rebuild /p:Configuration=Release
msbuild DualWallpaper\DualWallpaper.sln /t:Rebuild /p:Configuration=Release
msbuild DmtWallpaper\DmtWallpaper.sln /t:Rebuild /p:Configuration=Release
nuget install NUnit.ConsoleRunner -Version 3.18.3 -OutputDirectory DMT\packages
& .\DMT\packages\NUnit.ConsoleRunner.3.18.3\tools\nunit3-console.exe .\DMT\DMT.UnitTests\bin\Release\DMT.UnitTests.dll --workers=1
pwsh -File .\installer\Build-Installer.ps1
```

The [installer script](installer/Build-Installer.ps1) downloads and verifies WiX 3.14.1 or accepts an existing tool directory through `-WixBin`. The MSI is written to `dist/`.

**Installation note.** This fork's MSI upgrades an existing DMT 2.13 installation in place. Back up your profile before switching builds. The built-in update checker points to upstream releases. See the [installation and profile guide](README.txt) for details.

## Licence

This fork is distributed under the [GNU General Public License v3](COPYING.txt). Source files that permit later GPL versions retain that permission. The original copyright and [contributor credits](THANKS.txt) are preserved. The software is provided without warranty.
