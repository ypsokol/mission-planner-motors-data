# MotorGuard — knowledge file

Mission Planner plugin (.NET Framework 4.7.2, WinForms) showing load and temperature of 4, 6 or 8 motors (Quad X, Hexa X, Octo X, X8).
Owner: pilot in Ukraine, mobile app; chat in English; short answers led by the result.

## Owner decisions (keep)

- Only the three red notifications are Russian: Потеря тяги (default > 120 A), Перегрев (> 100 °C), Перегрузка (> 100 A); priority in that order; one at a time; text only (no motor, no value). Everything else is English, including "No link" / "No ESC data".
- Red background on every motor over any limit, independently.
- No debounce, no hysteresis, no smoothing, no timers of our own. Updates are driven by Mission Planner's plugin `Loop()` (loopratehz = 10) and only while the window is open.
- Open from the Flight Data map right-click menu only. No listeners or changes to Mission Planner apart from that one menu item (removed in Exit).
- Rings text = design "2b" (1.3.0): load 28 px (23 px when >= 100), temperature 15 px in the bottom gap, no M labels on rings.
- 1.4.0 looks: menu Background 100/80/60/40/20 % (background only) and Transparent design. Two own windows: `Backdrop` (Opacity, owns the interface, forwards mouse, shares the menu) under `MotorWindow` (TransparencyKey = `Renderer.Key` #0B0C0E when `Config.SeeThrough`). Plates for buttons, grey status, Tapes labels/readouts when see-through. Key-colour proof test guards that nothing is drawn in the key colour.
- 1.5.0 themes: colours live in `Themes/` (`Palette` base class + one class per theme + `Palettes.All`, shape from DESIGN.md section 4). Theme menu (right click / •••) saves `theme=`; Classic = the 1.4.0 look and the default, then Improved, Graphite, Night ops, High contrast, Ocean, Warm sand (values copied from DESIGN.md). "Rounded corners" menu item saves `rounded=` (off = no window region). Drawing code does not know colours, it reads `Paints` (built from the theme).
- 1.6.0 header: link dot (green live / yellow stale or no ESC data / red no link or plugin error) on the left, bare icons ••• pin ✕ on the right, no divider; tile only on hover (✕ red `#C42B1C`); see-through plates have no rim. Grey "No link"/"No ESC data" strips are replaced by the dot; only red alarms get a strip.
- 1.7.0 frames: Motors menu = Auto (default, from the vehicle) or a fixed frame, saved as `frame=`. Rings: window stays 224 wide, contents shrink, height follows the frame; Hexa = hexagon, Octo = circle, X8 = pairs side by side (outer = top ▲, inner = bottom ▼, the only mark on rings). **Tapes is not touched**: always M1–M4, while the red strip covers all motors.
- 1.8.0 copter profiles: Copter menu, chosen **by hand only** (owner: no recognition by copter ID, although `MAVState.SerialString` would allow it). Profile = name + frame + three limits; looks are common. In `settings.ini` the active one lives in the normal keys plus `profile=`, the others in `saved_profile=name|frame|overload|loss|overheat` lines. Wrong values are refused with a message, never corrected silently. The limit names in the window are the Russian notification texts (the only other Russian text).
- 1.8.0 notification: exactly the 1.7.0 strip (16 px, small white dot, text on the left, window heights 214 / 252 / 271 / 167); only the letters are bigger, 14 px instead of 9.5. Owner rejected a taller strip, centred text and a bigger dot.
- Designs: Rings (default) and Tapes, switched from the window menu (right click or •••). Header: ••• menu, pin, close. Close = hide.
- First release may flicker: whole-window repaint on change (DoubleBuffered).
- One edition only (no side-by-side build). No image docs / guide PNG.
- 1.1.0: open state remembered (`visible` in settings.ini). ShowNear saves visible=1 at once (no timer); ✕/Close saves visible=0; Exit calls `MotorWindow.Shutdown()` which keeps the real state; `Loaded()` reopens after adding the menu item (also when the map menu is missing). Pattern taken from MissionMap 1.2.0, without its 2 s delayed save.

## Layout

- `src/MotorGuard.Core` — engine (limits, link, peaks), config/settings store, log, fault guard, cached number strings. No WinForms, no MP.
- `src/MotorGuard.Plugin` — compiles Core sources in, so the release is a single `MotorGuard.dll`.
  - `MpReader.cs`: `MpNames` allowlist + compiled read-only getters (Expression property/field access, no boxing). Re-resolves when runtime types change; ResolveMain retries every 5 s.
  - `Renderer.cs`: logical 224 × 214 units, scaled by transform; draws background, header, message strip and calls one painter. `Paints.cs` owns every pen, brush and font (built once from the theme; `Renderer.SetTheme` rebuilds it and disposes the old one). `Themes/`: colours only, see Theme tokens below. `RingsPainter.cs` / `TapesPainter.cs`: one design each; a new design = a new painter.
  - `FrameLayout.cs`: ring offsets per frame; scale, centre and height are calculated from them. New frame = entry in Core `Frames` (enum, key, name, count, Auto rule) + one row here.
  - `ProfileWindow.cs`: the only window that takes the keyboard. Modeless and disposed on close; its buttons override `OnClick`, so the audit still allows events on our menu items only. Anything that changes the active copter closes it first.
  - `NoActivateWindow.cs`: base of `MotorWindow` and `Backdrop` (WS_EX_NOACTIVATE + MA_NOACTIVATE, guarded mouse entry points). Fix window-chrome bugs here, once.
  - `MotorWindow.cs`: manual drag, region for rounded corners, menu. The engine works on its own copy of the settings: every change goes through `Commit()`, which leaves a clone (`_forEngine`) that `PostData` takes over on the next tick. Every clickable menu item is created by `Item()` so Dispose unsubscribes it (Mono leak, see Lessons).
  - `MotorGuardPlugin.cs`: lifecycle; FDMenuMap read through the allowlisted getter.
- `refstubs/` compile-time MP stub; `tools/E2E` two runtime MP shapes + host; `tools/Audit` metadata audit; `tools/NUnitShim`, `tools/TestRunner`.

## Theme tokens (DESIGN.md names -> where MotorGuard uses them)

Background window; ChromeLine header line, frame arms, hairlines; Slate ring disc and tape track; Track empty arc track and frame body; Value numbers, limit tick; FooterText grey text, labels; InactiveValue stale/unknown; Green/Yellow/Red statuses (value only); GpsBad red notification strip; ButtonIcon header icons; ButtonHover header hover; ButtonBack + PlateHover + Border see-through plates and their rim. MotorGuard's own, derived in `Seal()` unless a theme sets them: AlarmRim, AlarmText, AlarmLabel, AlarmGlowTop/Bottom/TapeBottom, OkOnRed, AmberOnRed, RedOnRed. Not used from the doc: TitleText, TealTop/Bottom, Navy, Cold, Mode*, Inactive cards. New theme = one class + one line in `Palettes.All`; `ThemeTests` check it. The key colour `Renderer.Key` is fixed (not themed); very dark themes need the Long key-colour proof.

## Lessons (real Mission Planner, checked against master source 8563161)

- `MAVState.lastvalidpacket = DateTime.UtcNow` (UTC!). Compare in the stamp's own Kind (`MotorEngine.PacketAgeSeconds`). It lives on MAVState, not MAVLinkInterface.
- `MainV2.comPort` static property; `MAVLinkInterface.MAV` and `BaseStream` properties; `MAVState.cs` field; `CurrentState.escN_curr/_temp/_volt` and `armed` are float/bool auto-properties (escN_curr = cA/100).
- `MAVState.aptype` (enum MAV_TYPE: byte; 2 quad, 13 hexa **and Y6**, 14 octo **and X8**, 0 before the first heartbeat). `MAVState.FrameString` = any status text containing "frame", normally "Frame: OCTAQUAD/X" on connect (Copter 4.0: "OCTA_QUAD"); it can be overwritten in flight, so a text that names no octo keeps the current frame.
- ArduPilot `MotorDef` tables: motor number = array index + 1; the last column is the motor *test* order, not the motor number.
- `Plugin.loopratehz` and `NextRun` are virtual. Loop runs on one background thread shared by all plugins (exceptions logged by MP); Loaded runs on the UI thread via PluginInit; Exit runs on the plugin thread while the UI pumps DoEvents.
- ESC temperature is `uint8_t` in MAVLink and ArduPilot casts a signed value into it: -10 °C arrives as 246. `SanitizeTemp` reads 216-255 as value - 256; do not raise `TempMax` above 215.
- All plugins share one thread (`PluginThread` calls each `Loop()` in turn): a hung plugin freezes MotorGuard. Owner decision (2026-12-22): no watchdog timer, documented as a known limit.
- Never use Environment.TickCount for time (negative after 24.9 days); use `Clock.Seconds` (Stopwatch).
- Faults from Mission Planner objects must never switch the plugin off: back off, recover on first good read.
- An exception in `Loop()` must reach the window (`MotorWindow.PostFault`), otherwise old values look live.
- Tests must run outside UTC (TZ=Europe/Kyiv) and stubs must behave like MP over time (moving packet stamp).

## Lessons (Mono / runtime)

- `Control.DeviceDpi` does not exist on Mono (and older runtimes): JIT fails before the try block. Use `CreateGraphics().DpiX`.
- libgdiplus drops a string whose line height exceeds its layout rectangle even with NoClip: give text boxes headroom (UI test `HasText` guards it).
- Mono's ToolStripManager keeps disposed ContextMenuStrips alive; lambdas on menu items then keep the window alive. Use named handlers and unsubscribe in Dispose. Real use creates one window per session (close only hides).
- Test previews go next to the test DLL (`typeof(Ui).Assembly.Location`), not the runner's folder.

## Release checklist

Bump `Directory.Build.props` version; `./build-offline.sh` (Linux, or Git Bash on Windows; all gates must be green, there are no "known failures" any more); build `src/MotorGuard.Plugin/bin/Release/MotorGuard.dll` (not in git); update README / TESTING / this file; run `./build-offline.sh --quick` on a fresh checkout.
