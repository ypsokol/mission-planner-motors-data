# MotorGuard — knowledge file

Mission Planner plugin (.NET Framework 4.7.2, WinForms) showing load and temperature of 4 motors (Quad X).
Owner: pilot in Ukraine, mobile app; chat in English; short answers led by the result.

## Owner decisions (keep)

- Only the three red notifications are Russian: Потеря тяги (> 120 A), Перегрев (> 100 °C), Перегрузка (> 100 A); priority in that order; one at a time; text only (no motor, no value). Everything else is English, including "No link" / "No ESC data".
- Red background on every motor over any limit, independently.
- No debounce, no hysteresis, no smoothing, no timers of our own. Updates are driven by Mission Planner's plugin `Loop()` (loopratehz = 10) and only while the window is open.
- Open from the Flight Data map right-click menu only. No listeners or changes to Mission Planner apart from that one menu item (removed in Exit).
- Rings text = design "2b" (1.3.0): load 28 px (23 px when >= 100), temperature 15 px in the bottom gap, no M labels on rings.
- 1.4.0 looks: menu Background 100/80/60/40/20 % (background only) and Transparent design. Two own windows: `Backdrop` (Opacity, owns the interface, forwards mouse, shares the menu) under `MotorWindow` (TransparencyKey = `Renderer.Key` #0B0C0E when `Config.SeeThrough`). Plates for buttons, grey status, Tapes labels/readouts when see-through. Key-colour proof test guards that nothing is drawn in the key colour.
- 1.5.0 themes: colours live in `Themes/` (`Palette` base class + one class per theme + `Palettes.All`, shape from DESIGN.md section 4). Theme menu (right click / •••) saves `theme=`; Classic = the 1.4.0 look and the default, then Improved, Graphite, Night ops, High contrast, Ocean, Warm sand (values copied from DESIGN.md). "Rounded corners" menu item saves `rounded=` (off = no window region). Drawing code does not know colours, it reads `Paints` (built from the theme).
- 1.6.0 header: link dot (green live / yellow stale or no ESC data / red no link or plugin error) on the left, bare icons ••• pin ✕ on the right, no divider; tile only on hover (✕ red `#C42B1C`); see-through plates have no rim. Grey "No link"/"No ESC data" strips are replaced by the dot; only red alarms get a strip.
- Designs: Rings (default) and Tapes, switched from the window menu (right click or •••). Header: ••• menu, pin, close. Close = hide.
- First release may flicker: whole-window repaint on change (DoubleBuffered).
- One edition only (no side-by-side build). No image docs / guide PNG.
- 1.1.0: open state remembered (`visible` in settings.ini). ShowNear saves visible=1 at once (no timer); ✕/Close saves visible=0; Exit calls `MotorWindow.Shutdown()` which keeps the real state; `Loaded()` reopens after adding the menu item (also when the map menu is missing). Pattern taken from MissionMap 1.2.0, without its 2 s delayed save.

## Layout

- `src/MotorGuard.Core` — engine (limits, link, peaks), config/settings store, log, fault guard, cached number strings. No WinForms, no MP.
- `src/MotorGuard.Plugin` — compiles Core sources in, so the release is a single `MotorGuard.dll`.
  - `MpReader.cs`: `MpNames` allowlist + compiled read-only getters (Expression property/field access, no boxing). Re-resolves when runtime types change; ResolveMain retries every 5 s.
  - `Renderer.cs`: logical 224 × 214 units, scaled by transform; draws background, header, message strip and calls one painter. `Paints.cs` owns every pen, brush and font (built once from the theme; `Renderer.SetTheme` rebuilds it and disposes the old one). `Themes/`: colours only, see Theme tokens below. `RingsPainter.cs` / `TapesPainter.cs`: one design each; a new design = a new painter.
  - `NoActivateWindow.cs`: base of `MotorWindow` and `Backdrop` (WS_EX_NOACTIVATE + MA_NOACTIVATE, guarded mouse entry points). Fix window-chrome bugs here, once.
  - `MotorWindow.cs`: manual drag, region for rounded corners, menu. Every clickable menu item is created by `Item()` so Dispose unsubscribes it (Mono leak, see Lessons).
  - `MotorGuardPlugin.cs`: lifecycle; FDMenuMap read through the allowlisted getter.
- `refstubs/` compile-time MP stub; `tools/E2E` two runtime MP shapes + host; `tools/Audit` metadata audit; `tools/NUnitShim`, `tools/TestRunner`.

## Theme tokens (DESIGN.md names -> where MotorGuard uses them)

Background window; ChromeLine header line, frame arms, hairlines; Slate ring disc and tape track; Track empty arc track and frame body; Value numbers, limit tick; FooterText grey text, labels; InactiveValue stale/unknown; Green/Yellow/Red statuses (value only); GpsBad red notification strip; ButtonIcon header icons; ButtonHover header hover; ButtonBack + PlateHover + Border see-through plates and their rim. MotorGuard's own, derived in `Seal()` unless a theme sets them: AlarmRim, AlarmText, AlarmLabel, AlarmGlowTop/Bottom/TapeBottom, OkOnRed, AmberOnRed, RedOnRed. Not used from the doc: TitleText, TealTop/Bottom, Navy, Cold, Mode*, Inactive cards. New theme = one class + one line in `Palettes.All`; `ThemeTests` check it. The key colour `Renderer.Key` is fixed (not themed); very dark themes need the Long key-colour proof.

## Lessons (real Mission Planner, checked against master source 8563161)

- `MAVState.lastvalidpacket = DateTime.UtcNow` (UTC!). Compare in the stamp's own Kind (`MotorEngine.PacketAgeSeconds`). It lives on MAVState, not MAVLinkInterface.
- `MainV2.comPort` static property; `MAVLinkInterface.MAV` and `BaseStream` properties; `MAVState.cs` field; `CurrentState.escN_curr/_temp/_volt` and `armed` are float/bool auto-properties (escN_curr = cA/100).
- `Plugin.loopratehz` and `NextRun` are virtual. Loop runs on one background thread shared by all plugins (exceptions logged by MP); Loaded runs on the UI thread via PluginInit; Exit runs on the plugin thread while the UI pumps DoEvents.
- Never use Environment.TickCount for time (negative after 24.9 days); use `Clock.Seconds` (Stopwatch).
- Faults from Mission Planner objects must never switch the plugin off: back off, recover on first good read.
- Tests must run outside UTC (TZ=Europe/Kyiv) and stubs must behave like MP over time (moving packet stamp).

## Lessons (Mono / runtime)

- `Control.DeviceDpi` does not exist on Mono (and older runtimes): JIT fails before the try block. Use `CreateGraphics().DpiX`.
- libgdiplus drops a string whose line height exceeds its layout rectangle even with NoClip: give text boxes headroom (UI test `HasText` guards it).
- Mono's ToolStripManager keeps disposed ContextMenuStrips alive; lambdas on menu items then keep the window alive. Use named handlers and unsubscribe in Dispose. Real use creates one window per session (close only hides).
- Test previews go next to the test DLL (`typeof(Ui).Assembly.Location`), not the runner's folder.

## Release checklist

Bump `Directory.Build.props` version; `./build-offline.sh`; build `src/MotorGuard.Plugin/bin/Release/MotorGuard.dll` (not in git); update README / TESTING / this file; run `./build-offline.sh --quick` on a fresh checkout.
