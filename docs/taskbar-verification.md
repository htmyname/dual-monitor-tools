# Taskbar sizing verification

## 2.13.6 calibration check

The two 2560 × 1440 panels reported 531 × 298 mm to Windows. That data was unreliable. With test inputs of 18 inches on the primary and 18.5 inches on each secondary, DMT calculated 167.72 and 158.77 PPI respectively. The input diagonals are test values, not an independent physical measurement.

On the same three displays at 150%, the calibrated secondary profile was 45/23/42/15/30/94. Two activation cycles produced bar heights of 72, 68 and 68 physical pixels. Existing and newly maximized windows ended at Y = 1528, 1372 and 1372 with no gap. The native notification test app received a click from each display. Disabling customization restored the original 72 px heights and the stable Windows tray layout.

The settings test also selected **Match primary (pixels only)**, verified a 48 logical pixel bar and 24 logical pixel icons on the secondary, and checked that switching displays retained the diagonal overrides.

## 2.13.5 release check

Tested on Windows 11 x64 build 26100 with three physical monitors at 150% scaling. The primary display had 167 PPI and both secondary displays reported 122 PPI. Both secondary displays used **Match primary** with logical sizes of 35 for height, 18 for icons, 32 for button spacing, 12 for small icons, 23 for small buttons and 73% for the notification area.

| Display | Resolution | Bar height before | Bar height during test | Maximized bottom edge | Height after disabling |
| --- | --- | ---: | ---: | ---: | ---: |
| Primary | 2560 × 1600 | 72 | 72 | 1528 | 72 |
| Left | 2560 × 1440 | 72 | 53 | 1387 | 72 |
| Right | 2560 × 1440 | 72 | 53 | 1387 | 72 |

Values are physical pixels. All three displays started at desktop Y = 0. The same results were observed on a second activation in the same Explorer process. The tray test app received a left-click callback from each display. The temporary profile was discarded. Other Windows builds, vertical and auto-hidden taskbars were outside this check.

## Retest

1. Use a clean Windows session with a visible bottom taskbar on each display. Record the initial monitor and taskbar rectangles, button positions and notification icon counts. Use a temporary profile. Do not attach a second XAML diagnostics listener to an existing Explorer session.
2. Maximize a regular, resizable test window on each display. In **General → Taskbar**, select **Match all secondary displays** and enable sizing. Allow Explorer to finish its delayed layout passes.
3. Compare the extended DWM frame bounds with the monitor work area and the top of the taskbar window. Inspect the actual painted strip as well. A transparent gap inside the taskbar window will not show up in the DWM comparison. Check the Start logo, app icons, running indicators and the clock and date for clipping.
4. Restore and maximize the test windows again. Verify both the work area and the painted strip, including on displays with negative desktop coordinates.
5. Register a temporary notification icon with a unique label and log its callbacks. Open and close the overflow menu once to populate hidden icons. In **General → Tray**, select that icon and Quick Settings on each display. Check the network, sound and battery controls and the alignment of the clock.
6. Click only the test icon on each display and confirm each callback. For automation, use a separate process with a timeout. Confirm the point belongs to the correct taskbar and lies inside exactly one test icon rectangle before clicking.
7. Turn off tray filtering while leaving sizing on, then turn off sizing. Verify all three work areas and icon lists return to baseline. Repeat the sizing check without quitting DMT. Close the test app and verify the original layout again.
