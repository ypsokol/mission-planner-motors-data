# MotorGuard 1.8.0 — Mission Planner plugin

Shows load (A) and temperature (°C) of every motor of a 4, 6 or 8 motor copter, with one red notification when something is wrong.

## Install

1. Close Mission Planner.
2. **Unblock the zip first:** right-click the zip → Properties → tick **Unblock** → OK. (Windows blocks DLLs from downloaded zips; a blocked plugin silently does not load.)
3. Unpack and copy `MotorGuard.dll` into Mission Planner's `plugins` folder
   (usually `C:\Program Files (x86)\Mission Planner\plugins`).
4. Start Mission Planner.

## Use

- **Open:** Flight Data → right-click the map → **Motors: load and temperature**.
- **Close:** ✕ in the window header (the window is hidden; reopen it from the map menu).
- **Remembers open state:** if the window was open when Mission Planner closed, it opens again by itself at the next start, at the same place. If you closed it with ✕ (or Close in the menu), it stays closed until you choose it from the map menu.
- **Pin:** the pin button keeps the window on top (green = pinned).
- **Menu:** right-click the window or press **•••**: Rings / Tapes (design), Motors, Copter, Theme, Background, Transparent design, Rounded corners, Pin on top, Size (75–200 %), Close.
- **Motors:** which frame the Rings design shows. The choice is remembered.
  - **Auto (from vehicle)**, the default: follows the vehicle Mission Planner is connected to.
  - **4 - Quad X**, **6 - Hexa X**, **8 - Octo X** (eight arms), **8 - X8 coaxial** (four arms, two motors each): always this frame.
  - With 6 or 8 motors the window keeps its width; the rings get smaller and the height changes.
- **Copter:** a saved profile for each copter: name, motors and the three alarm limits. The menu shows the active one with its numbers, for example `Copter: Hexa 10  (60 / 72 A, 90 °C)`.
  - **Pick a copter** in the submenu: its limits and motors work at once and are remembered. The plugin does **not** recognise the copter by itself: switch it when you change copters.
  - **Edit…** changes the active copter, **New…** adds one (up to 20). Delete asks for a second press; the last copter cannot be deleted. The Motors menu also changes the active copter.
  - Allowed: Перегрузка 5–500 A, Потеря тяги 5–600 A and higher than Перегрузка, Перегрев 20–200 °C; a name of 1–24 characters without `|` and `#`. A wrong value is refused with a message, and the old limits stay active.
  - The edit window takes the keyboard while it is open, so edit on the ground. Mission Planner keeps working behind it.
  - Theme, size, background and position are common to all copters.
- **Theme** (Classic · Improved · Graphite · Night ops · High contrast · Ocean · Warm sand): the colours of the window. Classic is the look before 1.5.0 and stays the default. Green / yellow / red still only mean a value's status in every theme.
- **Rounded corners** (on/off): off gives a square window. Works with every look and size.
- **Background** (100 % solid · 80 · 60 · 40 · 20 %): fades only the dark plate behind the gauges. Rings, numbers, buttons and the notification stay 100 % solid.
- **Transparent design** (on/off): no background at all. Picking a Background level turns it off again.
- When the background is not solid, •••, pin and ✕ sit on round dark plates (no outline), and grey status text and Tapes readouts get solid plates too.
- With a faded background you can drag and right-click anywhere on the window. In the transparent design, clicks between the gauges go to the map: drag and right-click on a gauge or a button plate.
- **Move:** drag anywhere except the buttons.

Motors use ArduPilot's X numbering. Left to right, front of the copter first:

| Frame | Rows, front to back |
|---|---|
| Quad X | M3 M1 / M2 M4 |
| Hexa X | M3 M5 / M2 M1 / M6 M4 |
| Octo X | M5 M1 / M7 M3 / M6 M8 / M2 M4 |
| X8 | M2 M5 M6 M1 / M3 M8 M7 M4 |

On an X8 the outer ring of each pair is the top motor (▲) and the inner ring is the bottom motor (▼).
The **Tapes** design always shows M1–M4 only. The red notification still covers every motor, so on 6 or 8 motors use Rings to see which one it is.
In the Rings design each ring sits where its motor is on the frame (nose triangle = front): the big number is load in A, the number in the gap at the bottom is temperature in °C.

## Notifications (one at a time, red)

The limits belong to the active copter (menu **Copter**). These are the defaults:

| Condition (any motor)   | Text            |
|-------------------------|-----------------|
| load > 120 A            | **Потеря тяги** |
| temperature > 100 °C    | **Перегрев**    |
| load > 100 A            | **Перегрузка**  |

Priority when several are true: Потеря тяги → Перегрев → Перегрузка.
Every motor that is over a limit gets a red background, independently.
There is no delay and no smoothing: an alarm appears on the first sample above the limit and clears on the first sample at or below it.

Link dot (left of the header): green = data arrives, yellow = no packet for 5 s, or **No ESC data** (no ESC current, temperature or voltage at all — the ESCs send no telemetry; check ESC telemetry setup), red = no connection (port closed or no vehicle data), or a plugin error (with the text "Plugin error, see log"). Without a link the last values stay, greyed. Only the three red alarms get a text strip.

Colours on the gauges: green below 75 % of the limit, amber from 75 %, red above the limit. The white tick is the Перегрузка limit; the small marker is the highest load since arming.

## Settings file

`%LOCALAPPDATA%\MotorGuard\settings.ini` (written by the plugin; edit only while Mission Planner is closed):

```
visible=1          # window was open at last exit (written by the plugin)
bg_opacity=100     # 100, 80, 60, 40, 20
transparent=0
profile=Default    # name of the active copter; frame and the three limits below are its values
frame=auto         # auto, quad_x, hexa_x, octo_x, x8
theme=Classic      # Classic, Improved, Graphite, Night ops, High contrast, Ocean, Warm sand (unknown = Classic)
rounded=1          # 1 rounded corners, 0 square
overload_a=100
thrust_loss_a=120
overheat_c=100
lost_after_s=5
saved_profile=Hexa 10|hexa_x|60|72|90     # another copter: name|motors|Перегрузка|Потеря тяги|Перегрев; one line each
```

A file from an older version still works: its limits become the copter "Default". Going back to 1.7.0 keeps the active limits, but 1.7.0 drops the other copters the next time it saves.

Decimals may use a point or a comma (`80.5` or `80,5`), and a `# comment` after a value is fine. Invalid values fall back to safe defaults; the log names the settings that were ignored. Log: `%LOCALAPPDATA%\MotorGuard\motorguard.log` (capped at 256 KB).

If Mission Planner runs under another Windows account (for example "Run as administrator" with a separate admin account), both files are in **that** account's `%LOCALAPPDATA%`.

## What the plugin does and does not touch

- Adds one item to the Flight Data map right-click menu; removes it when Mission Planner closes.
- Reads only: `MainV2.comPort` → `MAV` → `cs` → `esc1..8_curr`, `esc1..8_temp`, `esc1..8_volt` (only to see that ESC telemetry is present), `armed`, plus `MAV.aptype` and `MAV.FrameString` (vehicle type and frame text, for Motors → Auto), `MAV.lastvalidpacket` and `BaseStream.IsOpen`.
- Never writes parameters, never sends anything to the vehicle, never changes Mission Planner settings, no event subscriptions on Mission Planner objects, no hooks, no P/Invoke.
- Faded and transparent looks use two of the plugin's own windows (a background window with WinForms `Opacity` under a see-through interface window with `TransparencyKey`); Windows does the blending.
- Reads telemetry only while its window is open (10 times per second, driven by Mission Planner's own plugin loop).

## Changes in 1.8.0

- **Copter profiles:** save motors and alarm limits for each copter and switch between them in the new **Copter** menu, also while Mission Planner runs. Before, the limits could be changed only in the settings file with Mission Planner closed.
- **Bigger red notification text:** 14 px instead of 9.5 px. The strip, its dot and the window size are the same as before.

## Changes in 1.7.0

- 6 and 8 motors: Hexa X, Octo X and X8 coaxial in the Rings design, with alarms for every motor. Quad X looks exactly as before; Tapes is unchanged.
- New **Motors** menu: Auto (from the connected vehicle) or a fixed frame.
- New smallest window size: 75 % (Size in the menu; 100 % stays the default).
- When the window grows at the bottom of the screen (more motors, bigger size) it moves up, so the red notification stays visible.
- **Fixed: false "Перегрев" in frost.** ArduPilot sends the ESC temperature as one byte without a sign, so -10 °C arrived as 246 °C. 216–255 is now read as -40 to -1 °C.
- **Fixed: hand-typed limits could be ignored.** `overload_a=80,5` or a comment after the value silently brought back the default limit.
- **Fixed: a plugin error looked like normal flight.** Old values stayed on screen as if live; now they turn grey with a red dot and "Plugin error, see log".
- Fixed: the window could stick to the mouse when the button was released outside it. Settings are written to the disk before they replace the old file.

## Changes in 1.6.0

- New header: a link dot on the left (green / yellow / red) and three bare icons on the right (•••, pin, ✕) straight on the window background. No divider line. A rounded tile appears only under the mouse; ✕ turns red. The pin is upright and turns green when on.
- The grey "No link" / "No ESC data" strips are gone: the link dot shows them.
- Transparent and faded looks: buttons keep their round plates, without the outline.
- Project: sources moved to the repository root; build output is no longer in git.

## Changes in 1.5.1

- **Fixed: window could stay blank** after a burst of failed paints (screen lock, remote desktop) until Mission Planner restarted. It now keeps repainting.
- **Fixed: Mission Planner's screen could stall** while the plugin read a slow or reconnecting link; reads no longer block painting.
- **Fixed: closing Mission Planner** could dispose the plugin windows on the wrong thread.
- Reconnects no longer rebuild all telemetry readers on every failed read.

## Changes in 1.5.0

- Colour themes from the right-click menu (Theme): Classic (the old look, default), Improved, Graphite, Night ops, High contrast, Ocean, Warm sand. The theme is remembered.
- Rounded corners can be switched off (Rounded corners in the menu).
- Code only: window code shared between the two windows, renderer split into colours / Rings / Tapes. Classic looks pixel for pixel like 1.4.0.

## Changes in 1.4.0

- Background opacity (100/80/60/40/20 %) for the background only, and a separate Transparent design, both in the right-click menu; buttons, status text and Tapes readouts on solid plates when see-through.

## Changes in 1.3.0

- Rings design: much bigger numbers (load 28 px, 23 px from 100 A up so it stays inside the ring; temperature 15 px in the ring gap). Motor labels removed from the rings; Tapes keeps M1–M4.

## Changes in 1.2.0

- **Fixed: always "No link" outside UTC.** Mission Planner stamps packets in UTC; 1.1.0 compared them with local time, so in Ukraine (UTC+2) every packet looked 2 hours old.
- **Fixed: "No link" forever on PCs running more than 24.9 days** (a millisecond counter that turns negative was used for retry timing).
- **Fixed: reading stopped for the whole session** after 50 Mission Planner errors (e.g. during reconnects). It now slows to once per second and returns to full speed on the first good read.
- "No ESC data" no longer appears on the ground when the ESCs report voltage but 0 A and no temperature.
- The window is asked to repaint only when a value changes.

## Known limits

- The active copter is chosen by hand. After changing copters, check the Copter line in the menu: with the wrong profile the alarms use the wrong limits.
- Quad X, Hexa X, Octo X and X8 only. Ring positions assume ArduPilot's **X** motor order: Plus, DJI, Betaflight and clockwise orders show the right values in the wrong place.
- A Y6 reports itself as a hexa, so Auto shows Hexa X with wrong positions. Tri, deca and dodeca copters are not supported.
- Auto tells an X8 from a flat octo by the frame text ArduPilot sends on connect. If that text did not arrive, it shows Octo X: choose X8 by hand.
- ESC number is taken as motor number. 6 and 8 motors are not yet tried with a real drone.
- Values come from ESC telemetry; most ESCs report ESC temperature, not motor temperature.
- If ESC telemetry stops while MAVLink keeps running, Mission Planner keeps the last ESC values and so does the plugin (no timer by design).
- Mission Planner runs all plugins on one shared thread. If another plugin hangs, the numbers here freeze and no new alarm can appear (no timer by design).
- The whole window repaints when a value changes (simple, may flicker slightly).
- Window corners are cut by a window region, so on Windows they look slightly jagged.
- Faded/transparent looks: smoothed edges of gauges show a thin dark outline over the map (intended, like a shadow). On Windows 7 with the basic theme, blending runs on the CPU and costs more.
- Tested against Mission Planner stubs. Versions 1.3.0, 1.4.0 and 1.6.0 load in real Mission Planner 1.3.83 on Windows; 1.7.0 and 1.8.0 have not been tried there yet.

## Build from source

See `TESTING.md`. One command: `./build-offline.sh` (or `--quick`), on Linux or in Git Bash on Windows.
