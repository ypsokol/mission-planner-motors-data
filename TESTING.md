# Testing MotorGuard

`./build-offline.sh` builds everything offline and runs every gate; `--quick` skips Long tests, the soak and the benchmark.
On Linux everything runs with `TZ=Europe/Kyiv` (UTC+2); E2E also runs in UTC and America/New_York. On Windows the PC's own time zone is used.
Requirements: Linux: .NET SDK 8 or newer, Mono 6.8+ with libgdiplus, Xvfb. Windows: Git Bash and the .NET SDK; test programs get a throw-away user profile, so the real MotorGuard settings and log are not touched. No network, no NuGet (NuGet.config clears all sources).

## Gates

| # | Gate | What it proves |
|---|------|----------------|
| 1 | Core tests (`tests/MotorGuard.Tests`) | Open state (`visible`) round-trips; first start is closed. Limits are strict (> 100), immediate on/off, per-motor red mask, message priority, no-link keeps last values and clears alarms, no-ESC status, arm resets peaks, NaN/Inf/out-of-range never alarm, config parsing of garbage, atomic settings writes, log rotation, fault rate-limit. **Long:** 6 M random hostile updates (invariants: red message ⇔ red motor; no link ⇒ no alarm; alarm ⇒ value over limit) and 1 M updates with zero GCs. |
| 2 | UI tests (`tests/MotorGuard.Plugin.Tests`) | Open state saved at once on show, cleared by ✕, kept when Mission Planner closes. Both designs in every state render; pixel checks that exactly the overloaded motors have a red background for all 16 masks in both designs; red strip only for red notifications; current value text present; all five sizes; header hover/pin; menu items are English, switch design/pin/size and persist; close hides and reopens in place; off-screen position pulled back; settings write failure is harmless; paint has no retained allocation. **Long:** 200 show/hide cycles (no growth), create/dispose bounded. Previews are written to `previews/`. |
| 3 | Read-only audit (`tools/Audit`) of the compiled DLL, metadata only | No P/Invoke or native module refs; only `Plugin`/`PluginHost` types and `Plugin..ctor`, `get_Host`, `set_loopratehz` (+ own overrides `Init`, `get_Version`) from Mission Planner; no `SetValue`, `Invoke`, `InvokeMember`, `AddEventHandler`, `Activator`, `Expression.Assign/Call`, `Marshal`, `Microsoft.Win32`, `System.Net`, message filters; only event accessors are `ToolStripItem.add/remove_Click` on our own items; every identifier-like string literal is in `tools/Audit/approved-strings.txt`. A deliberately bad plugin fails 7 checks. |
| 4 | E2E (`tools/E2E`, 3 time zones on Linux) | Release shape = current Mission Planner master (checked against its source): packet stamp on `MAVState` in **UTC**, stamp keeps moving like real packets. 8 s of throwing getters, then recovery within 3 s at full speed. ESC voltage without current/temperature is not 'No ESC data'. A host loads the DLL exactly like Mission Planner (`Assembly.LoadFile`) against two different Mission Planner shapes (properties vs fields, packet time on different objects, no BaseStream, extra ESCs, `Loaded` from a non-UI thread). Checks: menu item added and removed, window opens from the map menu, every notification and mask, packet age, port closed, missing vehicle state, getters that throw, garbage values, hidden window reads nothing, window reused, Loop always true, double Exit safe, **zero writes / sends / parameter calls / event subscriptions** on stub Mission Planner objects (every setter and event accessor counts a violation); restart with the window open reopens it without a click, restart after ✕ keeps it closed. |
| 4b | Chaos soak, 60 s | Random look changes (solid / 40 % / transparent), random link flaps, stale/never packets, closed port, missing state, throwing getters, garbage values, arming, window open/close at 10 Hz; must recover to normal and still detect overload; memory stable; Loop never blocks the shared plugin thread. |
| 5 | Performance | Window closed vs open, alternating, 2 × 20 s, telemetry crossing every limit every tick (full repaint each tick). |

## Release 1.8.0 (copter profiles, bigger notification)

- New Core tests (`ProfileTests`): an old file becomes "Default" with the same limits; 20 profiles with Cyrillic, quotes and `=` in names save and load exactly; damaged, duplicate and too many lines are skipped and logged; every wrong value is named and changes nothing; switch, edit, delete.
- New UI tests (`ProfileUiTests`): New / Edit / Delete / Cancel through the real menu and window; a switch changes limits and motors in the engine in the same step; a wrong value keeps the window open; one window, never modal, closed with the main window and whenever the active copter changes; a file that cannot be written is reported; 20 copters in the menu. **Long:** 50 open/close cycles, no growth.
- `Notification_BigText_InsideTheStrip_AtEverySize`: the three red texts and the plugin error, measured in pixels, in both designs, all frames and all five sizes.
- The gauge area of all 74 earlier previews is pixel-identical to 1.7.0; only the bottom strip changed.
- Windows 11 (.NET Framework 4.7.2 build): Core 43/43, UI 55/55, audit PASS (110 strings, event rules unchanged), E2E 63/63 (release shape) + 61/61 (dev shape), soak 60 s 10/10. Run as `./build-offline.sh --quick`, then the Long tests, the soak and the benchmark on their own. Not run: the Linux/mono pipeline.
- Benchmark on Windows (before the last change of the notification text), 2 x 20 s, % of one core: closed 0.3 / 1.0, solid 2.9 / 2.7, background 40 % 2.9 / 3.9, transparent 1.6 / 3.7, 8 motors 2.1 / 4.3; 0 GCs, 0 writes; Loop avg 0.2-0.3 ms, max 19 ms.

## Release 1.7.0 (6 and 8 motors)

- New tests: `FrameTests` (every alarm mask on Hexa X, Octo X and X8 turns exactly those rings red, at hand-written positions; rings inside the window and not overlapping; X8 marks; key-colour proof in all seven themes; paint time and memory; window size per frame, design and scale; Motors menu saved and applied; a growing window stays on screen), Core tests for the Auto rules and for motors the frame does not have, E2E checks that change the vehicle type. The soaks change the vehicle type at random.
- Quad and Tapes: all 54 earlier preview PNGs are byte-identical to 1.6.0.
- Audit round before release. New tests: a cold ESC (246 = -10 °C) raises no alarm while 101, 150 and 215 °C do; `80,5` and comments in the settings file, rejected settings named in the log; a bigger window size stays on screen; a drag ends when the button release was missed; an internal error shows "Plugin error" and clears (E2E). Not tested: the flush to disk before a settings file is replaced (needs a power cut).
- Two tests that always failed on Windows were wrong, not the plugin: `Updates_DoNotAllocate` counted the one-time number table and its own forced collections; `Rings_AllStates` expected a brighter "unknown" dash than Windows draws. The benchmark's write check could never fail the script (`! grep` under `set -e`); fixed.
- `./build-offline.sh` on Windows 11 (.NET Framework 4.7.2 build): all gates passed. Core 38/38, UI 47/47, audit PASS (102 strings, first recorded run since 1.4.0), E2E 63/63 (release shape) + 61/61 (dev shape), soak 60 s 10/10. Not run: the Linux/mono pipeline.
- Paint per frame (Windows, 100 %): quad 1.1-1.4 ms, hexa 1.7 ms, octo 1.7 ms, X8 1.5 ms, at most 10 times a second; no retained memory.
- Benchmark on Windows, 2 x 20 s, % of one core, every value changing on every tick: closed 0.5 / 0.8, solid 4.4 / 2.9, background 40 % 3.1 / 3.3, transparent 3.8 / 3.4, 8 motors 7.1 / 5.3; 0 GCs, 0 writes; Loop avg 0.2-0.3 ms, max 20 ms.

## Release 1.6.0 (header: link dot, bare icons)

- Checked on Windows (.NET Framework 4.7.2): Core 32/0, UI 33 pass, 1 known fail: `Rings_AllStates` (GDI+ text probe, unrelated). Not run on this PC: the Linux/mono pipeline, the audit, the soak and the benchmark: run `./build-offline.sh` before shipping.

## Release 1.5.0 (themes, rounded corners, shared window code)

- New tests (`ThemeTests`, plus extra checks in `SupportTests`): every theme sets every colour; names unique, `Find` ignores case and falls back to Classic; values, statuses, grey text, red strip and alarm text readable on their surfaces (≥ 4.5:1, grey text ≥ 4.0:1: **Improved is 4.32:1**, the doc's own colours); menu lists all themes, switches with the same renderer (background pixel changes at once), ticks follow, saved and used at start; unknown saved theme = Classic; old paint objects disposed on a switch; 50 switches retain no memory; Rounded corners toggles the region of both windows, persists, survives a size change. **Long:** key-colour proof for every theme (worst key pixel: 0/255 away from the background in six themes, 15/255 in High contrast, whose ring disc #111111 is almost the key colour). Preview PNGs for every theme × design × normal/alarm/no link are written to `previews/`.
- Classic is guarded by the existing tests: all 12 earlier preview PNGs are byte-identical to 1.4.0 after the refactor and after the themes.
- Checked on Windows (.NET Framework 4.7.2): Core 33/34, UI 36/37, E2E 54/54 + 52/52. Known and unrelated: `Rings_AllStates` (text probe, Windows GDI+ vs the Linux renderer) and Long `Updates_DoNotAllocate` (heap +128 KB on Windows; identical on the committed pre-themes source). **Not run on this PC:** the Linux/mono pipeline, the audit (needs net8), the soak and the benchmark: run `./build-offline.sh` before shipping.

## Results of release 1.4.0 (Linux, Mono 6.8, Xvfb, 2 cores, TZ=Europe/Kyiv)

- Core 34/34, UI 27/27, audit PASS (71 strings reviewed), E2E 54/54 (release shape, background 40 %) + 52/52 (dev shape, transparent design) in each of 3 time zones, soak 10/10 (60 s, 16 open/close, 15 look changes, +43 KB).
- New UI tests: **key-colour proof** — 54 frames (2 designs × 9 states × 3 scales) rendered with the real key and with magenta behind; no interface pixel is drawn in the key colour (worst key pixel is 99 % background, a 1 % smoothed edge). Button/status/Tapes plates present in see-through mode and absent in solid mode; menu levels drive both windows (backdrop opacity, bounds, move, size, pin, close, reopen, shutdown, dispose) and persist; 200 show/hide cycles with backdrop: no growth.
- Paint: solid 1.4 ms, see-through 0.7 ms per frame (key fill is not smoothed). Benchmark (window open, values changing every tick), % of one core: closed 0.90 / 0.85, solid 2.94 / 2.59, background 40 % 2.89 / 2.79, transparent 2.69 / 2.59 — no measurable difference between looks for the plugin; 0 GCs; Loop avg ~0.16 ms.
- Not measurable here: the Windows desktop compositor blending the two layered windows (graphics card on Windows 10/11).

## Results of release 1.3.0 (Linux, Mono 6.8, Xvfb, 2 cores, TZ=Europe/Kyiv)

- Same gates as 1.2.0, all green: core 34/34, UI 20/20 (now also checks the temperature text in the ring gap), audit PASS, E2E 49/49 + 47/47 in 3 time zones, soak 9/9.
- Paint 1.44 ms/frame. Benchmark: closed 1.05 / 0.90 %, open 2.79 / 2.84 % of one core (1.2.0: 2.84 / 3.04 %) → no change; 0 GCs; Loop avg 0.17 ms, max ~10 ms.

## Results of release 1.2.0 (Linux, Mono 6.8, Xvfb, 2 cores, TZ=Europe/Kyiv)

- Core 34/34, UI 20/20, audit PASS (66 strings reviewed), E2E 49/49 + 47/47 in each of 3 time zones, soak 9/9 (60 s, 12 open/close toggles, +45 KB).
- `Loop()` on Mission Planner's shared plugin thread: avg 0.17 ms, max ~7 ms (window open, values changing every tick); 0.002 ms with the window closed.
- Benchmark back to back, fresh settings per run, UTC: 1.1.0 closed 0.95 / 1.00 %, open 2.84 / 2.84 %; 1.2.0 closed 0.90 / 0.90 %, open 2.84 / 3.04 % of one core → no regression; about 2 % of one core for the window in the worst case (full repaint every tick, software rendering); **0 GCs** in every run.

## Bugs found by this test round (1.1.0 → 1.2.0)

1. Packet age used local time against Mission Planner's UTC stamp → permanent "No link" in UTC+2. Hidden because the test machine ran in UTC and the stubs used local time. Now: tests run in UTC+2, the stub mirrors real MP, unit tests use fixed clocks.
2. Retry pacing with `Environment.TickCount` → no reading at all on PCs up more than 24.9 days. Now a monotonic Stopwatch clock; retry survives clock jumps.
3. Reader fault counter never reset after good reads, and 50 faults stopped reading for the session. Now reset on success and a 1 Hz back-off instead of a stop. Found by the chaos soak.
4. Test-harness issues fixed: frozen packet stamp in the stub, benchmark baseline polluted by the remembered open window, Xvfb display collisions.

## Not covered here

- 1.8.0 in real Mission Planner, including typing in the copter window and where the keyboard goes when it closes (the plugin's member names were checked against the installed 1.3.83; stubs mirror its public shapes; members are resolved by name at runtime and missing ones degrade to "No link"/"No ESC data").
- ClearType text and DPI scaling as Windows draws them.
