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
- **2.13.7** adds persistent notification icon visibility rules by executable.
- **2.13.8** adds visual taskbar calibration and limits switch clicks to the visible control.
- **2.13.9** lets the pointer move freely across displays during calibration.
- **2.13.10** adds a single reset for all taskbar size profiles and calibrations.
- **2.13.11** adds explicit taskbar saves, profile copying and a retry for partial layouts.
- **2.13.12** guides visual calibration, restores per-monitor icon rules after window changes and adds executable pickers.
- **2.13.13** keeps temporary shortcuts available through the hidden icons menu, updates secondary trays in place and aligns snapped windows with resized taskbars.
- **2.13.14** checks this fork's GitHub releases for updates and opens project help on GitHub.
- **2.13.15** lists saved notification apps and lets you edit each app's name, executable and fallback monitor.

![Cursor settings with the primary area delay enabled](docs/cursor.png)

## Updates

Use **General → Preferences → Check for updates** to check the [latest stable GitHub release](https://github.com/htmyname/dual-monitor-tools/releases/latest) of this fork. The check runs only when requested. Select **View release** to read the notes or download an installer manually.

For MSI installations, **Download and install** appears when a newer release includes a matching installer and SHA-256 digest. DMT verifies the downloaded size and checksum before opening Windows Installer. Portable installations can open the release page.

## Dual Wallpaper

Open **Dual Wallpaper** and select one or more displays in the preview. Use **Ctrl + click** to select several displays. Choose your image under **Add Image**, adjust it under **Move/Zoom Image**, then choose **Save Image** to export it or **Set Wallpaper** to apply it.

## Cursor delay

Open **Cursor → Sticky**, enable **Delay locking when returning to primary working area** and choose 1–300 seconds. The default is 10 seconds.

In Sticky or Locked mode, returning from another display starts a period of free movement. Leaving the primary area cancels the countdown. Each return starts a new one. The existing keyboard and mouse exceptions remain available under **Free movement exceptions**. Free mode stays unrestricted.

## Windows notifications

In **General → Notifications**, enable **Move Windows notifications**. Choose one of nine positions and use **Margins** for additional spacing from the edges. Values are scaled for the target display. Click **Show test notification** to check your layout.

1. **Follow the sending app’s window** uses the frontmost visible window DMT can match. Turn it off to use fixed destinations even while apps are open.
2. **App defaults** lists saved apps and their fallback monitors. Select **Add app…**, choose a recent sender or type the exact name shown on the notification, and choose a monitor. Use **Browse…** to specify the executable if DMT needs help matching the window. Select **Add app** to save. Use **Edit** on any row to change its settings or remove the rule.
3. **Default monitor** starts on the primary monitor. You can choose another display or the monitor under the cursor. If a display is disconnected, DMT falls back to the next available choice, ending with the primary monitor.

DMT keeps saved rules in your profile across restarts and upgrades. A disconnected monitor stays assigned to the app until you change it. The 12 most recent senders are temporary suggestions in the app editor. Apps with identical sender names share a rule.

This optional feature uses Windows events and UI Automation to read the sender label. Windows may group simultaneous banners in one window, so they move together. Custom app pop-ups are outside its scope. Tested on Windows 11. Shell updates can affect detection. No Windhawk installation is required.

## Taskbar sizes (Windows 11 x64, experimental)

Open **General → Taskbar** and choose a display. **Apply taskbar sizes** is off by default. Enabling it applies the saved profiles using the same Explorer component as **General → Tray** and can restart Explorer. Test in a disposable Windows session first.

Edit one or more displays and select **Save changes** next to **Close**. With sizing enabled this applies all pending changes immediately. With sizing off it saves them for the next activation. You can switch displays or tabs without losing edits. Closing the settings window prompts you to save or discard pending edits. The global switch and confirmed reset take effect immediately.

**Copy to 1 secondary display** copies the selected profile to the other secondary display. The count reflects the available destinations. The source and primary display stay unchanged. Physical matching preserves the selected mode even when an older visual calibration exists. Only matching models with the same resolution share diagonal overrides or visual measurements. Other models use their own dimensions for physical matching.

Compare the preview with **Current bar** to check the actual height. If Windows keeps a previous size, select **Reapply sizes** to restore the original layout and retry the saved profiles on the existing connection.

| Profile | Height | App icon | Button width | Small icon | Small button | Notification area |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Compact | 34 | 16 | 28 | 12 | 24 | 71% |
| Standard | 48 | 24 | 44 | 16 | 32 | 100% |
| Large | 52 | 32 | 44 | 20 | 36 | 108% |

**Windows defaults** leaves the display untouched. **Match primary** uses the primary DMT profile or the standard Windows dimensions above when the primary is untouched. It multiplies logical dimensions by the target-to-primary physical pixel density ratio and the primary-to-target Windows scaling ratio. If Windows cannot report physical density, DMT matches rendered pixel counts. The recommendation is an estimate, rounded and bounded to keep controls usable. It updates on display changes.

Check the diagonal reported by Windows on each display. Some portable screens report the dimensions of a larger monitor. Under **Adjust sizes**, choose **Use actual diagonal (inches)** and enter the panel diagonal on each affected display, including the primary if needed. This overrides the estimate for DMT only. Turn it off to use the Windows value again. At 150% scaling, an 18-inch 2560 × 1600 primary with a 72 px bar and an 18.5-inch 2560 × 1440 secondary should give a 68 px secondary bar.

**Match primary (pixels only)** compensates for Windows scaling and ignores reported density. Equal pixel counts can still give different sizes in millimetres.

Use **Adjust sizes** to edit any of the six logical values. **Notification area** scales the native tray as a group, including the app icons, hidden-icons arrow, language indicator, quick settings, clock, date and bell. Tray visibility rules stay independent. The separate overflow window and flyouts retain their Windows sizes. The group scale is limited by the bar height.

The implementation uses Windows XAML controls and the existing DMT session. It was inspired by [Taskbar height and icon size by m417z](https://windhawk.net/mods/taskbar-icon-size). It uses the existing icon artwork, so enlarging a low-resolution icon can look soft. Windows controls small-icon mode. Labelled buttons retain room for their text.

Sizing supports visible bottom-docked bars. It temporarily adjusts each affected monitor's work area. Maximized windows and snapped tiles that touched the old bottom edge follow the new edge. After Windows Snap finishes, DMT checks the visible frame against the accepted work area and corrects small gaps or offsets from the default taskbar height. Turning sizing off releases those changes. If another shell tool or Windows build prevents correct placement, turn off sizing. See the [three-display verification procedure and results](docs/taskbar-verification.md).

**Reset all taskbar settings…** turns sizing off and clears custom sizes, diagonal overrides and visual calibrations for every display, including disconnected monitors. It preserves app visibility, per-monitor tray rules and cursor settings. The preview returns to the initial recommendations. Windows controls the actual taskbars until you enable sizing again.

### Visual calibration

Choose a secondary display in **General → Taskbar** and select **Calibrate visually**. This comparison works with sizing turned off. The blue square is the reference. The gold square sets the relative size for the selected display.

DMT suspends Sticky, Locked and the explicit monitor lock while the comparison is open. Leaving the comparison restores the active cursor mode on the display under the pointer. Calibration leaves your cursor preferences unchanged.

1. Look across the bezel. Drag either bright line until the top edges form a straight line, then select **Lines match**. For stacked displays, start with the left edges. This establishes a reference even if the screens sit at different heights.
2. Move the lower gold line to match the blue line. DMT locks the first pair of edges. Use the direction buttons for progressively smaller steps when changing direction, or choose **Auto-grow** and press **Space** to stop. Fine-tune with the wheel or arrows. Hold **Shift** for ten pixels. A known diagonal makes **Use physical estimate** available as an optional starting point.
3. Choose **Review match**. Check both pairs of lines. DMT divides the gold span by the blue span to calculate the relative density. A 100% result requires explicit confirmation. An older equal-pixel measurement remains unverified until you repeat the comparison.
4. Optionally share the result with secondary displays of the same hardware model and resolution. Choose **Use match**, then **Save changes** in Taskbar. **Esc** cancels the comparison.

**Match primary (visual)** uses the measured pixel ratio and Windows scaling. It ignores the reported physical dimensions. A different primary display or resolution requires a fresh comparison. Until then DMT matches pixel counts. **Adjust sizes → Clear visual calibration** removes the saved ratio for the selected display.

## Native tray icons (Windows 11 x64)

### Persistent tray icons

Open **General → Tray → Persistent tray icons**. Search for an application or type its executable name, including `.exe`, then choose a visibility rule. Turn on **Apply app visibility rules**. This works independently of the experimental multi-monitor extension.

| Rule | Effect |
| --- | --- |
| Windows default | Restores the native icon preference. A temporary shortcut stays in the hidden icons menu and can be pinned on individual displays. |
| Always visible | Pins the existing icon to the primary tray. Additional displays still follow their own rules. |
| Always hidden | Keeps the app in the Windows overflow menu and excludes identified icons from the other taskbars. |

Use **Browse** here or in **Notifications → App defaults** to select an executable. DMT uses only the file name. Rules ignore case and installation folder.

Some apps remove their icon when their window opens. With **Apply app visibility rules** on, DMT can provide a temporary shortcut if it previously saw a live icon for that process or the registered app has a display rule or an **Always visible** rule. Click the shortcut to show the window or right-click for window actions. The original menu returns with the native icon. Windows can briefly show a transition between registrations. **Refresh apps** updates the list of names, which can include previously installed apps.

For a shortcut only on the left display, select **Windows default**, enable **Customize the native Windows tray** and check only the left display in the app's row. Open the Windows hidden icons menu once and use **Refresh** if Explorer has not loaded the hidden items yet.

DMT saves the previous per-icon promotion values in its settings before changing the current user's Windows 11 notification preferences. It reacts to registration changes and taskbar creation events without polling. Disabling the rules or exiting DMT normally restores the previous preferences and keeps the rules for next time. If DMT exits unexpectedly, reopen it to recover saved preferences. Windows updates can change how Explorer handles these settings.

### Icons by monitor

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

**Installation note.** This fork's MSI upgrades an existing DMT 2.13 installation in place. Back up your profile before switching builds. Versions before 2.13.14 require a [manual download](https://github.com/htmyname/dual-monitor-tools/releases/latest) to switch to the new update source. See the [installation and profile guide](README.txt) for details.

## Licence

This fork is distributed under the [GNU General Public License v3](COPYING.txt). Source files that permit later GPL versions retain that permission. The original copyright and [contributor credits](THANKS.txt) are preserved. The software is provided without warranty.
