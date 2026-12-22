# Dual Monitor Tools

**Independent fork of [Dual Monitor Tools 2.13](https://dualmonitortool.sourceforge.net/) by Gerald Evans and contributors.** This repository is maintained by [@htmyname](https://github.com/htmyname) and is unaffiliated with the upstream project. The original source and releases are available on [SourceForge](https://sourceforge.net/projects/dualmonitortool/).

Dual Monitor Tools is a collection of Windows utilities for moving the cursor and windows between monitors, creating shortcuts, taking snapshots and managing wallpapers.

## Changes in this fork

Modified by @htmyname on 2026-12-22. See the [change log](CHANGES.txt) for details.

- **2.13.1** adds a configurable delay before cursor restrictions resume, reorganises the WinForms settings window and loads pages on demand.
- **2.13.2** fixes overlapping labels, black backgrounds and unnecessary scroll bars when resizing the settings window.
- **2.13.3** routes Windows notification banners by app and monitor.
- **2.13.4** adds independent app selection for each native Windows 11 tray.
- **2.13.5** adds experimental taskbar sizing and physical-size recommendations for mixed-DPI displays.
- **2.13.6** adds per-display diagonal calibration and shows the estimated rendered sizes in pixels.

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

## Taskbar sizes (Windows 11 x64, experimental)

Open **General → Taskbar** to preview a profile for each display. The preview works with the extension off. **Match all secondary displays** links the secondary profiles to the primary display and leaves its profile unchanged. **Apply taskbar sizes** is off by default. Enabling it uses the same Explorer component as **General → Tray** and can restart Explorer. Test in a disposable Windows session first.

| Profile | Height | App icon | Button width | Small icon | Small button | Notification area |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Compact | 34 | 16 | 28 | 12 | 24 | 71% |
| Standard | 48 | 24 | 44 | 16 | 32 | 100% |
| Large | 52 | 32 | 44 | 20 | 36 | 108% |

**Windows defaults** leaves the display untouched. **Match primary** uses the primary DMT profile or the standard Windows dimensions above when the primary is untouched. It multiplies logical dimensions by the target-to-primary physical pixel density ratio and the primary-to-target Windows scaling ratio. If Windows cannot report physical density, DMT matches rendered pixel counts. The recommendation is an estimate, rounded and bounded to keep controls usable. It updates on display changes.

Check the diagonal reported by Windows on each display. Some portable screens report the dimensions of a larger monitor. Choose **Use actual diagonal (inches)** and enter the panel diagonal on each affected display, including the primary if needed. This overrides the estimate for DMT only. Turn it off to use the Windows value again. At 150% scaling, an 18-inch 2560 × 1600 primary with a 72 px bar and an 18.5-inch 2560 × 1440 secondary should give a 68 px secondary bar.

If the diagonal is unknown, choose **Match primary (pixels only)**. This compensates for Windows scaling and ignores reported density. Equal pixel counts can still give different sizes in millimetres.

Use **Adjust sizes** to edit any of the six logical values. **Notification area** scales the native tray as a group, including the app icons, hidden-icons arrow, language indicator, quick settings, clock, date and bell. Tray visibility rules stay independent. The separate overflow window and flyouts retain their Windows sizes. The group scale is limited by the bar height.

The implementation uses Windows XAML controls and the existing DMT session. It was inspired by [Taskbar height and icon size by m417z](https://windhawk.net/mods/taskbar-icon-size). It uses the existing icon artwork, so enlarging a low-resolution icon can look soft. Windows controls small-icon mode. Labelled buttons retain room for their text.

Sizing supports visible bottom-docked bars. It temporarily adjusts each affected monitor's work area and resizes maximized windows that filled the old work area. Turning it off releases those changes. If another shell tool or Windows build prevents correct placement, turn off sizing. See the [three-display verification procedure and results](docs/taskbar-verification.md).

## Native tray icons (Windows 11 x64)

In **General → Tray**, turn on **Customize the native Windows tray**. Each column is a physical display. Enable the Windows taskbar on all displays first.

- Check **All apps** on the primary display to include hidden icons and future apps. Check specific rows on other displays to copy just those icons.
- To move an icon, check the destinations and clear its original column. Multiple icons registered by one executable share its rule when DMT can identify the executable.
- **Quick settings** controls the native network, volume and battery group for each display. The clock and Windows overflow menu keep their original behavior.
- **Tray preferences → Reset to Windows defaults** clears the rules. Turning the feature off restores the original tray lists and retains the rules. Launch DMT again to open settings if you hide its icon.

The optional DmtTray.dll component uses Windows XAML Diagnostics in Explorer. DMT sends per-window visibility choices and size profiles to the extension. It restores the original Windows lists and sizes when DMT disconnects. The DLL may stay mapped until sign-out. Avoid combining this feature with another XAML diagnostics tool targeting the taskbar.

During development, repeated diagnostics connections caused Explorer to restart on Windows 11. The extension now reuses the original connection when toggled and blocks a second registration in that Explorer process. If you close DMT completely and reopen it, taskbar customization can be unavailable until sign-out. Toggling was tested in one live Explorer session on Windows 11 build 26100.

This is experimental. Windows builds and third-party shell customizations can change the tray structure. Some icons only expose a label. Identical labels can share a setting, and changing labels can require reselection. Use **Refresh** if Windows delays an update. An app may still position its own menu on the primary monitor.

## Build on Windows

Use a Windows developer shell with MSBuild, NuGet CLI, the .NET Framework 4.0 Client Profile and 4.5 reference assemblies, and PowerShell 7. The tests target .NET Framework 4.5. Building the native tray component requires Windows 11 x64 and stable x64 Rust with the MSVC build tools or MinGW-w64 binutils on PATH. The installer builds it automatically. For a portable build, run **installer\Build-Tray.ps1** after MSBuild. Run these commands from the repository root.

```powershell
nuget restore DMT\DMT.sln
msbuild DMT\DMT.sln /t:Rebuild /p:Configuration=Release
msbuild DualWallpaper\DualWallpaper.sln /t:Rebuild /p:Configuration=Release
msbuild DmtWallpaper\DmtWallpaper.sln /t:Rebuild /p:Configuration=Release
nuget install NUnit.ConsoleRunner -Version 3.18.3 -OutputDirectory DMT\packages
& .\DMT\packages\NUnit.ConsoleRunner.3.18.3\tools\nunit3-console.exe .\DMT\DMT.UnitTests\bin\Release\DMT.UnitTests.dll --workers=1
pwsh -File .\installer\Test-Tray.ps1
pwsh -File .\installer\Build-Installer.ps1
```

The [installer script](installer/Build-Installer.ps1) downloads and verifies WiX 3.14.1 or accepts an existing tool directory through `-WixBin`. The MSI is written to `dist/`.

The native test script runs real XAML controls and a hidden test window in the test process. It does not connect to Explorer. With MSVC it requires the Windows SDK manifest tool on PATH.

**Installation note.** This fork's MSI upgrades an existing DMT 2.13 installation in place. Back up your profile before switching builds. The built-in update checker points to upstream releases. See the [installation and profile guide](README.txt) for details.

## Licence

This fork is distributed under the [GNU General Public License v3](COPYING.txt). Source files that permit later GPL versions retain that permission. The original copyright and [contributor credits](THANKS.txt) are preserved. The software is provided without warranty.
