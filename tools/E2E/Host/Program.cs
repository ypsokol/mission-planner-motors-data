// E2E host. Usage:
//   E2EHost.exe e2e   <MotorGuard.dll>
//   E2EHost.exe bench <MotorGuard.dll> <seconds> <window 0|1> [look] [motors 4|8]
// The MissionPlanner.dll next to this exe decides which Mission Planner shape is tested.
using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using MissionPlanner.TestSupport;

internal static class Program
{
    private static MissionPlanner.Plugin.Plugin _plugin;
    private static volatile bool _runLoop;
    private static volatile int _loopFalse;
    private static int _fails, _passes;

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            if (args.Length >= 2 && args[0] == "e2e") return E2E(args[1]);
            if (args.Length >= 3 && args[0] == "soak") return Soak(args[1], double.Parse(args[2], System.Globalization.CultureInfo.InvariantCulture));
            if (args.Length >= 4 && args[0] == "bench") return Bench(args[1], double.Parse(args[2], System.Globalization.CultureInfo.InvariantCulture), args[3] == "1", args.Length >= 5 ? args[4] : "solid", args.Length >= 6 ? int.Parse(args[5]) : 4);
            Console.WriteLine("usage: e2e <dll> | bench <dll> <seconds> <window 0|1>");
            return 2;
        }
        catch (Exception ex)
        {
            Console.WriteLine("HOST CRASH: " + ex);
            return 3;
        }
    }

    private static MissionPlanner.Plugin.Plugin Load(string dll)
    {
        // Same as Mission Planner: LoadFile, then create every non-abstract Plugin subclass.
        var asm = Assembly.LoadFile(System.IO.Path.GetFullPath(dll));
        var types = asm.GetTypes().Where(t => typeof(MissionPlanner.Plugin.Plugin).IsAssignableFrom(t) && !t.IsAbstract).ToArray();
        Check(types.Length == 1, "exactly one plugin class (" + types.Length + ")");
        var p = (MissionPlanner.Plugin.Plugin)Activator.CreateInstance(types[0]);
        p.Assembly = asm;
        return p;
    }

    private static void Check(bool ok, string what)
    {
        if (ok) { _passes++; Console.WriteLine("  PASS " + what); }
        else { _fails++; Console.WriteLine("  FAIL " + what); }
    }

    private static object Internal(object o, string name)
    {
        var p = o.GetType().GetProperty(name, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
        return p?.GetValue(o, null);
    }

    private static string Debug()
    {
        var g = _plugin.GetType().GetField("_guard", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(_plugin);
        var cons = g.GetType().GetMethod("Consecutive").Invoke(g, new object[] { 8 });
        var cnt = g.GetType().GetMethod("Count").Invoke(g, new object[] { 8 });
        var lc = _plugin.GetType().GetField("_loopCount", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(_plugin);
        var e = Internal(_plugin, "Engine");
        return "readerFaults=" + cnt + " consecutive=" + cons + " loopCount=" + lc + " link=" + Internal(e, "Link") + " loopCalls=" + _loopCalls;
    }

    private static string Message() { var e = Internal(_plugin, "Engine"); return e == null ? "?" : Internal(e, "Message").ToString(); }
    private static string Frame() { var e = Internal(_plugin, "Engine"); return e == null ? "?" : Internal(e, "Frame").ToString(); }
    private static int Mask() { var e = Internal(_plugin, "Engine"); return e == null ? -1 : (int)Internal(e, "AlarmMask"); }

    private static bool WaitFor(Func<bool> cond, int ms = 2000)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < ms)
        {
            Application.DoEvents();
            if (cond()) return true;
            Thread.Sleep(10);
        }
        return cond();
    }

    private static long _loopCalls, _loopTicks, _loopMaxTicks;

    private static Thread StartLoop(double hz)
    {
        _runLoop = true;
        _loopCalls = 0; _loopTicks = 0; _loopMaxTicks = 0;
        var t = new Thread(() =>
        {
            int period = (int)(1000 / hz);
            while (_runLoop)
            {
                long t0 = Stopwatch.GetTimestamp();
                try { if (!_plugin.Loop()) _loopFalse++; }
                catch (Exception ex) { Console.WriteLine("  FAIL Loop threw into host: " + ex.Message); _fails++; }
                finally
                {
                    long d = Stopwatch.GetTimestamp() - t0;
                    _loopCalls++; _loopTicks += d; if (d > _loopMaxTicks) _loopMaxTicks = d;
                }
                Thread.Sleep(period);
            }
        }) { IsBackground = true, Name = "MP plugin thread" };
        t.Start();
        return t;
    }

    private static MissionPlanner.Plugin.Plugin NewInstance(MissionPlanner.Plugin.Plugin old, MissionPlanner.Plugin.PluginHost host)
    {
        var p = (MissionPlanner.Plugin.Plugin)Activator.CreateInstance(old.GetType());
        p.Assembly = old.Assembly;
        Driver.SetHost(p, host);
        return p;
    }

    private static double LoopAvgMs() { return _loopCalls == 0 ? 0 : _loopTicks * 1000.0 / Stopwatch.Frequency / _loopCalls; }
    private static double LoopMaxMs() { return _loopMaxTicks * 1000.0 / Stopwatch.Frequency; }

    /// <summary>Chaos: link flaps, closed port, missing state, throwing getters, garbage values, window open/close, at 10 Hz.</summary>
    private static int Soak(string dll, double seconds)
    {
        var host = Driver.NewHost();
        var handle = host.FDMenuMap.Handle;
        _plugin = Load(dll);
        Driver.SetHost(_plugin, host);
        Check(_plugin.Init() && _plugin.Loaded(), "soak: plugin loaded");
        var item = host.FDMenuMap.Items[host.FDMenuMap.Items.Count - 1];
        item.PerformClick();
        var window = Internal(_plugin, "Window") as Form;
        Driver.Connect(true); Driver.PacketAge(0.1); Driver.Armed(true);
        var rnd = new Random(7);
        float[] garbage = { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -1e30f, 1e30f, 0f, 100f, 100.01f, 120f, 120.01f, 250f, -40f };
        var loop = StartLoop(10);
        var sw = Stopwatch.StartNew();
        long mem0 = GC.GetTotalMemory(true);
        int toggles = 0, looks = 0;
        while (sw.Elapsed.TotalSeconds < seconds)
        {
            int r = rnd.Next(100);
            if (r < 3) Driver.PacketAge(rnd.Next(3) == 0 ? -1 : rnd.NextDouble() * 12);
            else if (r < 6) Driver.PacketAge(0.05);
            else if (r < 8) Driver.Connect(rnd.Next(2) == 0);
            else if (r < 10) Driver.NullCs = rnd.Next(2) == 0;
            else if (r < 12) Driver.ThrowInCs = rnd.Next(3) == 0;
            else if (r < 14) Driver.Armed(rnd.Next(2) == 0);
            else if (r < 15 && window != null)
            {
                toggles++;
                if (window.Visible) window.GetType().GetMethod("PressButton", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance)
                    .Invoke(window, new object[] { Enum.Parse(window.GetType().Assembly.GetType("MotorGuard.Plugin.HeaderButton"), "Close") });
                else item.PerformClick();
            }
            else if (r < 17 && window != null && window.Visible) { looks++; Look(window, new[] { "solid", "bg40", "transparent" }[rnd.Next(3)]); }
            if (r == 20) { int k = rnd.Next(4); Driver.Vehicle(new[] { 0, 2, 13, 14 }[k], rnd.Next(2) == 0 ? "Frame: OCTAQUAD/X" : "Frame: OCTA/X"); }
            for (int i = 0; i < 8; i++)
                Driver.Esc(i, rnd.Next(8) == 0 ? garbage[rnd.Next(garbage.Length)] : (float)(rnd.NextDouble() * 140),
                              rnd.Next(8) == 0 ? garbage[rnd.Next(garbage.Length)] : (float)(rnd.NextDouble() * 120));
            Driver.Volt(rnd.Next(10) == 0 ? 0 : 16.4f);
            WaitFor(() => false, 50);
        }
        // settle into a known good state: the plugin must recover fully
        Driver.NullCs = false; Driver.ThrowInCs = false; Driver.Connect(true); Driver.PacketAge(0.05);
        Driver.Vehicle(2, "Frame: QUAD/X");   // ESC 5-8 keep garbage: a quad must ignore it
        if (!window.Visible) item.PerformClick();
        for (int i = 0; i < 4; i++) Driver.Esc(i, 40, 50);
        Check(WaitFor(() => Message() == "None" && Mask() == 0, 3000), "soak: recovers to normal after chaos (" + Message() + ")");
        Driver.Esc(2, 105, 50);
        Check(WaitFor(() => Message() == "Overload" && Mask() == 4, 3000), "soak: still detects overload afterwards (" + Message() + ")");
        _runLoop = false; loop.Join();
        GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
        long mem1 = GC.GetTotalMemory(true);
        Check(_loopFalse == 0, "soak: Loop always returned true");
        Check(mem1 - mem0 < 4 * 1024 * 1024, "soak: managed memory stable (" + (mem1 - mem0) / 1024 + " KB)");
        Check(LoopMaxMs() < 50, string.Format(System.Globalization.CultureInfo.InvariantCulture, "soak: Loop never blocks the shared plugin thread (avg {0:0.000} ms, max {1:0.00} ms over {2} calls)", LoopAvgMs(), LoopMaxMs(), _loopCalls));
        Check(_plugin.Exit(), "soak: Exit");
        Check(Driver.Violations == 0, "soak: no writes/subscriptions on Mission Planner objects (" + Driver.LastViolation + ")");
        Check(toggles > 5 && looks > 5, "soak: exercised open/close (" + toggles + ") and look changes (" + looks + ")");
        Console.WriteLine(string.Format("SOAK {0:0} s, {1} open/close toggles, {4} look changes: passed {2}, failed {3}", sw.Elapsed.TotalSeconds, toggles, _passes, _fails, looks));
        return _fails == 0 ? 0 : 1;
    }

    private static void Look(Form window, string look)
    {
        var t = window.GetType();
        if (look == "bg40") t.GetMethod("SetBgOpacity").Invoke(window, new object[] { 40 });
        else if (look == "transparent") { t.GetMethod("SetBgOpacity").Invoke(window, new object[] { 100 }); t.GetMethod("ToggleTransparent").Invoke(window, null); }
        else if (look == "solid") t.GetMethod("SetBgOpacity").Invoke(window, new object[] { 100 });
        WaitFor(() => false, 100);
    }

    private static Form BackdropOf(Form window)
    {
        return window.GetType().GetProperty("BackdropForTest", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(window, null) as Form;
    }

    private static bool ShowsFault(Form window)
    {
        window.Refresh();   // paint now: _paint is the state on screen
        var paint = window.GetType().GetField("_paint", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(window);
        return (bool)paint.GetType().GetField("Fault").GetValue(paint);
    }

    private static void AllEsc(float c, float t) { for (int i = 0; i < 4; i++) Driver.Esc(i, c, t); }

    private static int E2E(string dll)
    {
        Console.WriteLine("E2E against Mission Planner shape: " + Driver.Shape + ", time zone offset " + TimeZoneInfo.Local.GetUtcOffset(DateTime.Now));
        var host = Driver.NewHost();
        var map = host.FDMenuMap;
        var handle = map.Handle; // real MP: the map menu already has a window handle
        map.Items.Add("Existing MP item");
        int before = map.Items.Count;

        _plugin = Load(dll);
        Driver.SetHost(_plugin, host);
        Check(_plugin.Init(), "Init returns true");
        Check(Math.Abs(_plugin.loopratehz - 10) < 0.01, "plugin asks Mission Planner for 10 Hz Loop()");

        if (Driver.Shape == "dev")
        {
            // Loaded from a non-UI thread: the plugin must marshal the menu change to the UI thread.
            bool r = false;
            var th = new Thread(() => r = _plugin.Loaded()); th.Start(); th.Join();
            Check(r, "Loaded (from plugin thread) returns true");
        }
        else Check(_plugin.Loaded(), "Loaded returns true");
        Check(WaitFor(() => map.Items.Count == before + 1), "exactly one item added to the map menu");
        var item = map.Items[map.Items.Count - 1];
        Check(item.Text == "Motors: load and temperature", "menu text in English: '" + item.Text + "'");
        Check(!item.Text.Any(ch => ch >= 0x400 && ch <= 0x4FF), "no Cyrillic outside notifications");

        Driver.Connect(true); Driver.PacketAge(0.1); Driver.Armed(true);
        AllEsc(45, 50);
        var loop = StartLoop(10);
        Thread.Sleep(300);
        Check(Message() == "NoLink" || Message() == "?", "window closed: plugin does not read (" + Message() + ")");

        item.PerformClick();
        var window = Internal(_plugin, "Window") as Form;
        Check(window != null && WaitFor(() => window.Visible), "map menu click opens the window");
        Check(WaitFor(() => Message() == "None"), "normal flight: no notification (" + Message() + ")");
        Check(window != null && window.Text == "MotorGuard", "window title");
        string look = Driver.Shape == "release" ? "bg40" : "transparent";
        Look(window, look);
        var backdrop = BackdropOf(window);
        Check(look == "bg40" ? backdrop.Visible && Math.Abs(backdrop.Opacity - 0.4) < 0.01 : !backdrop.Visible,
            "look " + look + ": backdrop " + (backdrop.Visible ? "shown at " + backdrop.Opacity : "hidden"));
        Check(window.TransparencyKey.ToArgb() != 0 && Math.Abs(window.Opacity - 1.0) < 0.001, "look " + look + ": interface see-through and 100 % opaque");

        Driver.Esc(1, 108, 60);
        Check(WaitFor(() => Message() == "Overload" && Mask() == 2), "M2 108 A -> Перегрузка, only M2 red (" + Message() + ", mask " + Mask() + ")");
        Driver.Esc(2, 70, 104);
        Check(WaitFor(() => Message() == "Overheat" && Mask() == 6), "M3 104 C -> Перегрев wins, M2+M3 red (" + Message() + ", mask " + Mask() + ")");
        Driver.Esc(3, 125, 60);
        Check(WaitFor(() => Message() == "ThrustLoss" && Mask() == 14), "M4 125 A -> Потеря тяги, M2+M3+M4 red (" + Message() + ", mask " + Mask() + ")");
        AllEsc(45, 50);
        Check(WaitFor(() => Message() == "None" && Mask() == 0), "back to normal clears at once (" + Message() + ")");

        Driver.PacketAge(10);
        Check(WaitFor(() => Message() == "NoLink"), "packets 10 s old -> No link");
        Driver.PacketAge(0.1);
        Check(WaitFor(() => Message() == "None"), "packets again -> normal");
        Driver.PacketAge(-1);
        Check(WaitFor(() => Message() == "NoLink"), "never received a packet -> No link");
        Driver.PacketAge(0.1);

        if (Driver.Shape == "release")
        {
            Driver.Connect(false);
            Check(WaitFor(() => Message() == "NoLink"), "port closed -> No link");
            Driver.Connect(true);
            Check(WaitFor(() => Message() == "None"), "port open -> normal");
        }

        Driver.NullCs = true;
        Check(WaitFor(() => Message() == "NoLink"), "missing vehicle state -> No link");
        Driver.NullCs = false;
        Driver.ThrowInCs = true;
        Check(WaitFor(() => Message() == "NoLink"), "Mission Planner getter throws -> No link, plugin survives");
        Driver.ThrowInCs = false;
        Check(WaitFor(() => Message() == "None"), "recovers after getter stops throwing");
        // 1.1.0 bug: 50 faults (not even consecutive) switched reading off until restart.
        Driver.ThrowInCs = true;
        Thread.Sleep(8000);   // ~80 faults in a row: back-off to 1 Hz
        Driver.ThrowInCs = false;
        Check(WaitFor(() => Message() == "None", 3000), "after 8 s of throwing getters the plugin recovers within 3 s (" + Message() + ", " + Debug() + ")");
        Driver.Esc(0, 101, 50);
        Check(WaitFor(() => Message() == "Overload", 1000), "and is back at full speed (overload within 1 s)");
        Driver.Esc(0, 45, 50);

        AllEsc(0, 0);
        Check(WaitFor(() => Message() == "NoEscData"), "ESC values all zero -> No ESC data");
        Driver.Volt(16.4f);
        Check(WaitFor(() => Message() == "None"), "disarmed on the ground: 0 A, no temperature, but ESC voltage present -> not 'No ESC data' (" + Message() + ")");
        Driver.Volt(0);
        AllEsc(float.NaN, float.PositiveInfinity);
        Check(WaitFor(() => Message() == "NoEscData" && Mask() == 0), "garbage ESC values -> no alarm");
        AllEsc(45, 50);
        Check(WaitFor(() => Message() == "None"), "normal again");

        // an internal fault must be visible, not look like a normal flight
        var engine = Internal(_plugin, "Engine");
        var peak = engine.GetType().GetField("_peak", BindingFlags.NonPublic | BindingFlags.Instance);
        var goodPeak = peak.GetValue(engine);
        peak.SetValue(engine, null);
        Check(WaitFor(() => ShowsFault(window)), "internal fault -> the window shows 'Plugin error'");
        peak.SetValue(engine, goodPeak);
        Check(WaitFor(() => !ShowsFault(window) && Message() == "None"), "and recovers with the next good update (" + Message() + ")");

        // vehicle type -> frame, window height and which motors count
        Driver.Esc(5, 105, 50);
        Thread.Sleep(300);
        Check(Frame() == "QuadX" && Message() == "None", "quad ignores ESC 6 data (" + Frame() + ", " + Message() + ")");
        int quadHeight = window.Height;
        Driver.Vehicle(13, "Frame: HEXA/X");
        Check(WaitFor(() => Frame() == "HexaX" && Mask() == 32 && Message() == "Overload"), "hexa connected -> 6 motors, M6 105 A is reported (" + Frame() + ", mask " + Mask() + ")");
        Check(WaitFor(() => window.Height > quadHeight), "window grows for the hexa (" + window.Height + ")");
        Driver.Vehicle(14, "Frame: OCTAQUAD/X"); Driver.Esc(5, 45, 50); Driver.Esc(7, 45, 104);
        Check(WaitFor(() => Frame() == "X8" && Mask() == 128 && Message() == "Overheat"), "X8 connected -> 8 motors, M8 104 C is reported (" + Frame() + ", mask " + Mask() + ")");
        Driver.Vehicle(14, "EKF origin frame set");
        Thread.Sleep(300);
        Check(Frame() == "X8", "an unrelated frame message keeps X8 (" + Frame() + ")");
        Driver.Vehicle(14, "Frame: OCTA/X");
        Check(WaitFor(() => Frame() == "OctoX"), "flat octo -> Octo X");
        Driver.Vehicle(2, "Frame: QUAD/X");
        Check(WaitFor(() => Frame() == "QuadX" && Message() == "None" && window.Height == quadHeight), "back to a quad: 4 motors, old size, no alarm (" + Frame() + ", " + Message() + ")");

        // close button hides; reading stops
        window.GetType().GetMethod("PressButton", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance)
            .Invoke(window, new object[] { Enum.Parse(window.GetType().Assembly.GetType("MotorGuard.Plugin.HeaderButton"), "Close") });
        Check(WaitFor(() => !window.Visible), "close button hides the window");
        Check(!backdrop.Visible, "close hides the backdrop too");
        Driver.Esc(0, 130, 50);
        Thread.Sleep(400);
        Check(Message() == "None", "hidden window: telemetry not read (" + Message() + ")");
        item.PerformClick();
        Check(WaitFor(() => window.Visible && Message() == "ThrustLoss"), "reopen from map menu: same window, live again (" + Message() + ")");
        Check(Internal(_plugin, "Window") == window, "window reused, not recreated");

        _runLoop = false; loop.Join();
        Check(_loopFalse == 0, "Loop always returned true");
        bool exited = false;
        var exitThread = new Thread(() => exited = _plugin.Exit()); exitThread.Start(); exitThread.Join();   // MP calls Exit on its plugin thread
        Check(exited, "Exit (from plugin thread) returns true");
        Check(WaitFor(() => map.Items.Count == before), "Exit removes the menu item");
        Check(WaitFor(() => window.IsDisposed), "Exit disposes the window");
        Check(backdrop.IsDisposed, "Exit disposes the backdrop");
        Check(_plugin.Exit(), "second Exit is safe");
        Check(Driver.Violations == 0, "no writes, sends, parameter calls or event subscriptions on Mission Planner objects (" + Driver.Violations + " " + Driver.LastViolation + ")");
        Check(map.Items[before - 1].Text == "Existing MP item", "Mission Planner's own menu items untouched");

        // Restart 1: window was open when Mission Planner closed -> reopens by itself.
        var p2 = NewInstance(_plugin, host);
        Check(p2.Init() && p2.Loaded(), "restart: Init and Loaded return true");
        var w2 = Internal(p2, "Window") as Form;
        Check(w2 != null && WaitFor(() => w2.Visible), "restart: window that was open reopens without a click");
        Check(look == "bg40" ? WaitFor(() => BackdropOf(w2).Visible) : !BackdropOf(w2).Visible, "restart: look " + look + " restored");
        Check(WaitFor(() => map.Items.Count == before + 1), "restart: one menu item again");
        w2.GetType().GetMethod("PressButton", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance)
            .Invoke(w2, new object[] { Enum.Parse(w2.GetType().Assembly.GetType("MotorGuard.Plugin.HeaderButton"), "Close") });
        Check(WaitFor(() => !w2.Visible), "restart: pilot closes the window");
        Check(p2.Exit(), "restart: Exit");
        WaitFor(() => map.Items.Count == before);

        // Restart 2: pilot had closed it -> stays closed until chosen from the map menu.
        var p3 = NewInstance(_plugin, host);
        Check(p3.Init() && p3.Loaded(), "restart 2: Init and Loaded");
        WaitFor(() => false, 300);
        Check(Internal(p3, "Window") == null, "restart 2: closed window stays closed");
        Check(p3.Exit(), "restart 2: Exit");
        Check(Driver.Violations == 0, "restarts: still no writes or subscriptions on Mission Planner objects");

        Console.WriteLine(string.Format("E2E {0}: passed {1}, failed {2}", Driver.Shape, _passes, _fails));
        return _fails == 0 ? 0 : 1;
    }

    private static int Bench(string dll, double seconds, bool window, string look, int motors)
    {
        var host = Driver.NewHost();
        var handle = host.FDMenuMap.Handle;
        _plugin = Load(dll);
        Driver.SetHost(_plugin, host);
        _plugin.Init(); _plugin.Loaded();
        Driver.Vehicle(motors == 8 ? 14 : 2, motors == 8 ? "Frame: OCTA/X" : "Frame: QUAD/X");
        Driver.Connect(true); Driver.PacketAge(0.1); Driver.Armed(true);
        if (window)
        {
            host.FDMenuMap.Items[host.FDMenuMap.Items.Count - 1].PerformClick();
            Look(Internal(_plugin, "Window") as Form, look);
        }
        WaitFor(() => false, 500);

        var proc = Process.GetCurrentProcess();
        int g0 = GC.CollectionCount(0), g1 = GC.CollectionCount(1), g2 = GC.CollectionCount(2);
        var cpu0 = proc.TotalProcessorTime;
        var sw = Stopwatch.StartNew();
        _runLoop = true;
        // Telemetry changes every tick and crosses every limit: worst case, a full repaint per tick.
        var feeder = new Thread(() =>
        {
            int k = 0;
            while (_runLoop)
            {
                for (int i = 0; i < motors; i++)
                {
                    double ph = k * 0.07 + i;
                    Driver.Esc(i, (float)(80 + 50 * Math.Sin(ph)), (float)(85 + 20 * Math.Cos(ph)));
                }
                k++;
                Thread.Sleep(100);
            }
        }) { IsBackground = true };
        feeder.Start();
        var loop = StartLoop(10);
        while (sw.Elapsed.TotalSeconds < seconds) { Application.DoEvents(); Thread.Sleep(5); }
        _runLoop = false; loop.Join(); feeder.Join();
        proc.Refresh();
        double cpu = (proc.TotalProcessorTime - cpu0).TotalMilliseconds / sw.Elapsed.TotalMilliseconds * 100.0;
        Console.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "BENCH motors={10} window={0} look={9} seconds={1:0} cpu={2:0.00}% gen0={3} gen1={4} gen2={5} loop_avg={6:0.000}ms loop_max={7:0.00}ms violations={8}",
            window ? 1 : 0, sw.Elapsed.TotalSeconds, cpu, GC.CollectionCount(0) - g0, GC.CollectionCount(1) - g1, GC.CollectionCount(2) - g2,
            LoopAvgMs(), LoopMaxMs(), Driver.Violations, window ? look : "-", motors));
        _plugin.Exit();
        WaitFor(() => false, 200);
        return Driver.Violations == 0 ? 0 : 1;
    }
}
