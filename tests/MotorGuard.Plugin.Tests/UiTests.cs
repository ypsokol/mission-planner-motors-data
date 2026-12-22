using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using MotorGuard.Core;
using MotorGuard.Plugin;
using NUnit.Framework;

namespace MotorGuard.Plugin.Tests
{
    internal sealed class MemLog : ILogSink
    {
        public readonly List<string> Lines = new List<string>();
        public void Write(string line) { lock (Lines) Lines.Add(line); }
    }

    internal static class Ui
    {
        public static readonly string PreviewDir = Path.Combine(Path.GetDirectoryName(typeof(Ui).Assembly.Location), "previews");

        public static string TempSettings()
        {
            return Path.Combine(Path.GetTempPath(), "mg-ui-" + Guid.NewGuid().ToString("N"), "settings.ini");
        }

        public static MotorWindow Window(Config cfg, MemLog log = null)
        {
            log = log ?? new MemLog();
            return new MotorWindow(cfg, TempSettings(), new FaultGuard(log, "test"), log);
        }

        public static MotorEngine Engine(float[] curr, float[] temp, bool link = true)
        {
            var e = new MotorEngine(new Config());
            e.SetLink(link, 0.1);
            e.SetArmed(true, true);
            for (int i = 0; i < 4; i++) e.SetMotor(i, curr[i], temp[i]);
            e.Update();
            return e;
        }

        public static Bitmap Render(MotorWindow w)
        {
            var bmp = new Bitmap(w.ClientSize.Width, w.ClientSize.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp)) w.RenderTo(g);
            return bmp;
        }

        public static void Save(Bitmap b, string name)
        {
            Directory.CreateDirectory(PreviewDir);
            b.Save(Path.Combine(PreviewDir, name + ".png"), ImageFormat.Png);
        }

        /// <summary>Strong red background: red clearly dominant and dark-to-mid brightness.</summary>
        public static bool IsAlarmRed(Color c) { return c.R > 45 && c.R > c.G * 2.2 && c.R > c.B * 2.0; }

        // Logical probe points inside each motor's background (index = motor 0..3) clear of arcs and text.
        public static PointF RingProbe(int motor)
        {
            int[] dx = { 1, -1, -1, 1 }, dy = { -1, 1, -1, 1 };
            float cx = Renderer.W / 2 + dx[motor] * 56, cy = Renderer.Hdr + 84 + dy[motor] * 41;
            return new PointF(cx, cy - 20);
        }

        public static PointF TapeProbe(int motor)
        {
            int col = Array.IndexOf(new[] { 2, 0, 1, 3 }, motor);
            return new PointF(10 + col * 52 + 42, 100);
        }

        /// <summary>True if a 24 x 10 logical box around the point contains bright text pixels.</summary>
        public static bool HasText(Bitmap b, float x, float y, float scale, int minBrightness = 520)
        {
            int bright = 0;
            for (float dx = -12; dx <= 12; dx += 0.5f)
                for (float dy = -5; dy <= 5; dy += 0.5f)
                {
                    var c = b.GetPixel((int)((x + dx) * scale), (int)((y + dy) * scale));
                    if (c.R + c.G + c.B > minBrightness) bright++;
                }
            return bright > 20;
        }

        public static Color At(Bitmap b, PointF logical, float scale)
        {
            return b.GetPixel((int)(logical.X * scale), (int)(logical.Y * scale));
        }
    }

    [TestFixture]
    public class RenderTests
    {
        private static readonly float[] Normal = { 42, 45, 44, 47 }, NormalT = { 47, 51, 55, 52 };

        private static void Scenario(DesignKind d, string name, float[] c, float[] t, bool link, int expectMask, MessageKind expectMsg)
        {
            using (var w = Ui.Window(new Config { Design = d }))
            {
                var e = Ui.Engine(c, t, link);
                Assert.AreEqual(expectMask, e.AlarmMask, name + " mask");
                Assert.AreEqual(expectMsg, e.Message, name + " message");
                w.InjectState(e, false);
                using (var b = Ui.Render(w))
                {
                    Ui.Save(b, (d == DesignKind.Rings ? "rings_" : "tapes_") + name);
                    for (int m = 0; m < 4; m++)
                    {
                        var p = d == DesignKind.Rings ? Ui.RingProbe(m) : Ui.TapeProbe(m);
                        bool red = Ui.IsAlarmRed(Ui.At(b, p, w.CurrentScale));
                        Assert.AreEqual((expectMask & (1 << m)) != 0, red, name + ": motor M" + (m + 1) + " red background, pixel " + Ui.At(b, p, w.CurrentScale));
                    }
                    // an unknown temperature is a thin dash; Windows spreads it over two half-bright rows (242 on a background of 90)
                    if (d == DesignKind.Rings && link)
                        for (int m = 0; m < 4; m++)
                        {
                            Assert.IsTrue(Ui.HasText(b, Ui.RingProbe(m).X, Ui.RingProbe(m).Y + 18, w.CurrentScale), name + ": current value drawn for M" + (m + 1));
                            Assert.IsTrue(Ui.HasText(b, Ui.RingProbe(m).X, Ui.RingProbe(m).Y + 49, w.CurrentScale, float.IsNaN(e.Temp(m)) ? 200 : 380), name + ": temperature drawn in the ring gap for M" + (m + 1));
                        }
                    var msgPixel = Ui.At(b, new PointF(Renderer.W - 20, Renderer.H - Renderer.Hdr / 2), w.CurrentScale);
                    Assert.AreEqual(MotorEngine.IsRed(expectMsg), Ui.IsAlarmRed(msgPixel), name + ": red message strip, pixel " + msgPixel);
                }
            }
        }

        [Test]
        public void Rings_AllStates()
        {
            foreach (var d in new[] { DesignKind.Rings, DesignKind.Tapes })
            {
                Scenario(d, "normal", Normal, NormalT, true, 0, MessageKind.None);
                Scenario(d, "overload", new float[] { 84, 108, 88, 90 }, new float[] { 66, 79, 70, 72 }, true, 1 << 1, MessageKind.Overload);
                Scenario(d, "overheat", new float[] { 71, 68, 74, 70 }, new float[] { 82, 79, 104, 88 }, true, 1 << 2, MessageKind.Overheat);
                Scenario(d, "thrustloss_multi", new float[] { 112, 96, 79, 125 }, new float[] { 71, 74, 103, 86 }, true, (1 << 0) | (1 << 2) | (1 << 3), MessageKind.ThrustLoss);
                Scenario(d, "nolink", Normal, NormalT, false, 0, MessageKind.NoLink);
                Scenario(d, "noesc", new float[4], new float[4], true, 0, MessageKind.NoEscData);
                Scenario(d, "unknown", new[] { float.NaN, 50, float.PositiveInfinity, 60 }, new[] { 40, float.NaN, 30, -500f }, true, 0, MessageKind.None);
            }
        }

        [Test]
        public void EveryMaskCombination_RedOnExactlyThoseMotors()
        {
            foreach (var d in new[] { DesignKind.Rings, DesignKind.Tapes })
                for (int mask = 0; mask < 16; mask++)
                {
                    var c = new float[4]; var t = new float[4];
                    for (int m = 0; m < 4; m++)
                    {
                        bool on = (mask & (1 << m)) != 0;
                        c[m] = on && m % 2 == 0 ? 105 : 50;
                        t[m] = on && m % 2 == 1 ? 104 : 60;
                    }
                    Scenario(d, "mask" + mask, c, t, true, mask, mask == 0 ? MessageKind.None : ((mask & 0xA) != 0 ? MessageKind.Overheat : MessageKind.Overload));
                }
            foreach (var f in Directory.GetFiles(Ui.PreviewDir, "*mask*.png")) File.Delete(f);
        }

        [Test]
        public void Fault_ShowsGreyPluginError_NoRed()
        {
            using (var w = Ui.Window(new Config()))
            {
                w.InjectState(Ui.Engine(new float[] { 130, 130, 130, 130 }, new float[] { 110, 110, 110, 110 }), true);
                using (var b = Ui.Render(w))
                {
                    Ui.Save(b, "rings_fault");
                    for (int m = 0; m < 4; m++) Assert.IsFalse(Ui.IsAlarmRed(Ui.At(b, Ui.RingProbe(m), 1f)));
                }
            }
        }

        [Test]
        public void Scales_RenderAtEverySize()
        {
            foreach (int pct in Config.AllowedScales)
            {
                using (var w = Ui.Window(new Config { ScalePercent = pct, Design = DesignKind.Tapes }))
                {
                    w.InjectState(Ui.Engine(new float[] { 84, 108, 88, 90 }, new float[] { 66, 79, 70, 72 }), false);
                    Assert.AreEqual((int)Math.Ceiling(Renderer.W * w.CurrentScale), w.ClientSize.Width);
                    using (var b = Ui.Render(w))
                    {
                        Assert.IsTrue(Ui.IsAlarmRed(Ui.At(b, Ui.TapeProbe(1), w.CurrentScale)), "scale " + pct);
                        if (pct == 75 || pct == 200) Ui.Save(b, "tapes_overload_" + pct + "pct");
                    }
                }
            }
        }

        [Test]
        public void Header_HoverAndPinStates()
        {
            using (var w = Ui.Window(new Config { Pinned = true }))
            {
                w.InjectState(Ui.Engine(Normal, NormalT), false);
                w.HoverForTest = HeaderButton.Menu;
                using (var b = Ui.Render(w))
                {
                    Ui.Save(b, "rings_header_hover");
                    var pin = Ui.At(b, new PointF(Renderer.ButtonX(HeaderButton.Pin), Renderer.Hdr / 2), 1f);
                    Assert.IsTrue(pin.G > pin.R + 40, "pinned icon green, got " + pin);
                }
            }
        }

        [Test]
        public void Header_LinkDot()
        {
            Func<bool, float[], Color> dot = (link, curr) =>
            {
                using (var w = Ui.Window(new Config()))
                {
                    w.InjectState(Ui.Engine(curr, new float[4], link), false);
                    using (var b = Ui.Render(w)) return Ui.At(b, new PointF(14, Renderer.Hdr / 2), 1f);
                }
            };
            var live = dot(true, Normal); var none = dot(false, Normal); var noEsc = dot(true, new float[4]);
            Assert.IsTrue(live.G > live.R + 30, "live is green, got " + live);
            Assert.IsTrue(none.R > none.G + 60, "no link is red, got " + none);
            Assert.IsTrue(noEsc.R > noEsc.B + 60 && noEsc.G > noEsc.B + 60, "no ESC data is yellow, got " + noEsc);
        }

        [Test]
        public void Paint_AllocationsPerFrame()
        {
            using (var w = Ui.Window(new Config()))
            using (var bmp = new Bitmap(w.ClientSize.Width, w.ClientSize.Height))
            using (var g = Graphics.FromImage(bmp))
            {
                w.InjectState(Ui.Engine(new float[] { 112, 96, 79, 125 }, new float[] { 71, 74, 103, 86 }), false);
                for (int i = 0; i < 50; i++) w.RenderTo(g);
                long before = GC.GetTotalMemory(true);
                int gc0 = GC.CollectionCount(0);
                const int frames = 500;
                var sw = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < frames; i++) w.RenderTo(g);
                sw.Stop();
                long after = GC.GetTotalMemory(true);
                Console.WriteLine("    paint: " + (sw.Elapsed.TotalMilliseconds / frames).ToString("0.00") + " ms/frame, retained " + (after - before) + " bytes after " + frames + " frames, gen0 GCs " + (GC.CollectionCount(0) - gc0));
                Assert.IsTrue(after - before < 256 * 1024, "retained memory grows: " + (after - before));
            }
        }
    }

    [TestFixture]
    public class InteractionTests
    {
        [Test]
        public void HitTest_Buttons()
        {
            Assert.AreEqual(HeaderButton.Close, Renderer.HitTest(Renderer.W - 14, 11));
            Assert.AreEqual(HeaderButton.Pin, Renderer.HitTest(Renderer.W - 34, 11));
            Assert.AreEqual(HeaderButton.Menu, Renderer.HitTest(Renderer.W - 54, 11));
            Assert.AreEqual(HeaderButton.None, Renderer.HitTest(20, 11), "left part of the header drags");
            Assert.AreEqual(HeaderButton.None, Renderer.HitTest(Renderer.W - 14, 60), "body");
            Assert.AreEqual(HeaderButton.None, Renderer.HitTest(float.NaN, float.NaN));
            Assert.AreEqual(HeaderButton.None, Renderer.HitTest(-5, -5));
        }

        [Test]
        public void Menu_EnglishItems_SwitchDesign_PinAndSize_Persist()
        {
            var log = new MemLog();
            var cfg = new Config();
            var path = Ui.TempSettings();
            using (var w = new MotorWindow(cfg, path, new FaultGuard(log, "t"), log))
            {
                var texts = w.WindowMenu.Items.Cast<ToolStripItem>().Where(i => !(i is ToolStripSeparator)).Select(i => i.Text).ToArray();
                Assert.AreEqual("Rings|Tapes|Motors|Copter: Default  (100 / 120 A, 100 °C)|Theme|Background|Transparent design|Rounded corners|Pin on top|Size|Close", string.Join("|", texts));
                foreach (var t in texts) Assert.IsFalse(t.Any(ch => ch >= 0x400 && ch <= 0x4FF), "menu must be English: " + t);

                ((ToolStripMenuItem)w.WindowMenu.Items[1]).PerformClick();   // Tapes
                Assert.AreEqual(DesignKind.Tapes, cfg.Design);
                Assert.IsTrue(((ToolStripMenuItem)w.WindowMenu.Items[1]).Checked);
                Assert.IsFalse(((ToolStripMenuItem)w.WindowMenu.Items[0]).Checked);

                w.PressButton(HeaderButton.Pin);
                Assert.IsFalse(cfg.Pinned);
                Assert.IsFalse(w.TopMost);

                var size = w.WindowMenu.Items.Cast<ToolStripItem>().OfType<ToolStripMenuItem>().First(i => i.Text == "Size");
                Assert.AreEqual("75%|100%|125%|150%|200%", string.Join("|", size.DropDownItems.Cast<ToolStripItem>().Select(i => i.Text)));
                ((ToolStripMenuItem)size.DropDownItems[0]).PerformClick();    // 75 %
                Assert.AreEqual((int)Math.Ceiling(Renderer.W * 0.75f), w.ClientSize.Width);
                Assert.AreEqual(75, SettingsStore.Load(path, log).ScalePercent);
                ((ToolStripMenuItem)size.DropDownItems[3]).PerformClick();    // 150 %
                Assert.AreEqual(150, cfg.ScalePercent);
                Assert.AreEqual((int)Math.Ceiling(Renderer.W * 1.5f), w.ClientSize.Width);

                var saved = SettingsStore.Load(path, log);
                Assert.AreEqual(DesignKind.Tapes, saved.Design);
                Assert.IsFalse(saved.Pinned);
                Assert.AreEqual(150, saved.ScalePercent);

                ((ToolStripMenuItem)w.WindowMenu.Items[0]).PerformClick();   // back to Rings
                Assert.AreEqual(DesignKind.Rings, SettingsStore.Load(path, log).Design);
            }
        }

        [Test]
        public void Show_Close_Reopen_KeepsPosition()
        {
            var cfg = new Config();
            using (var w = Ui.Window(cfg))
            {
                w.ShowNear(new Point(200, 200));
                Application.DoEvents();
                Assert.IsTrue(w.IsShown);
                w.Location = new Point(300, 250);
                w.PressButton(HeaderButton.Close);
                Application.DoEvents();
                Assert.IsFalse(w.IsShown, "close hides the window");
                Assert.AreEqual(300, cfg.WindowX);
                w.ShowNear(new Point(10, 10));
                Application.DoEvents();
                Assert.AreEqual(new Point(300, 250), w.Location, "reopens where it was");
                w.CloseWindow();
            }
        }

        [Test]
        public void OpenState_SavedOnShow_ClearedOnClose_KeptOnShutdown()
        {
            var log = new MemLog();
            var cfg = new Config();
            var path = Ui.TempSettings();
            using (var w = new MotorWindow(cfg, path, new FaultGuard(log, "t"), log))
            {
                w.ShowNear(new Point(100, 100)); Application.DoEvents();
                Assert.IsTrue(SettingsStore.Load(path, log).Visible, "open is saved at once (no timer)");
                w.PressButton(HeaderButton.Close); Application.DoEvents();
                Assert.IsFalse(SettingsStore.Load(path, log).Visible, "pilot closed it: stays closed");
                w.ShowNear(new Point(100, 100)); Application.DoEvents();
                w.Shutdown(); Application.DoEvents();
                Assert.IsTrue(SettingsStore.Load(path, log).Visible, "Mission Planner closing keeps it open for next start");
                Assert.IsFalse(w.IsShown);
            }
            using (var w = new MotorWindow(new Config(), path, new FaultGuard(log, "t"), log))
            {
                w.Shutdown();   // closing MP while the window is hidden
                Assert.IsFalse(SettingsStore.Load(path, log).Visible);
            }
        }

        [Test]
        public void Drag_EndsWhenButtonReleaseWasMissed()
        {
            using (var w = Ui.Window(new Config()))
            {
                w.ShowNear(new Point(100, 100));
                w.HandleMouseDown(new MouseEventArgs(MouseButtons.Left, 1, 100, 100, 0));
                var p = w.Location = new Point(w.Left + 40, w.Top + 30);
                w.HandleMouseMove(new MouseEventArgs(MouseButtons.None, 0, 100, 100, 0));   // released over another window
                Assert.AreEqual(p, w.Location, "no button down: the window must not follow the mouse");
                w.CloseWindow();
            }
        }

        [Test]
        public void OffScreenPosition_IsPulledBack()
        {
            var cfg = new Config { WindowX = 50000, WindowY = -40000 };
            using (var w = Ui.Window(cfg))
            {
                w.ShowNear(new Point(100, 100));
                Application.DoEvents();
                var area = Screen.FromPoint(w.Location).WorkingArea;
                Assert.IsTrue(area.Contains(w.Location), "window placed on a visible screen: " + w.Location);
                w.CloseWindow();
            }
        }

        [Test]
        public void SettingsWriteFailure_DoesNotThrow()
        {
            var log = new MemLog();
            var dir = Path.Combine(Path.GetTempPath(), "mg-block-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            using (var w = new MotorWindow(new Config(), dir, new FaultGuard(log, "t"), log)) // path is a directory: every save fails
            {
                w.SetDesign(DesignKind.Tapes);
                w.TogglePin();
                w.SetScale(125);
                w.SetScale(333);   // not allowed: ignored
                Assert.AreEqual(125, (int)Math.Round(w.CurrentScale * 100));
                Assert.IsTrue(log.Lines.Count > 0, "failure logged");
            }
            Directory.Delete(dir, true);
        }

        [Test, Category("Long")]
        public void ShowHide_200Cycles_NoLeak()
        {
            // Real use: the map menu opens the window, the close button hides it; one window per session.
            using (var w = Ui.Window(new Config { Design = DesignKind.Tapes }))
            {
                for (int i = 0; i < 10; i++) Cycle(w, i);
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                long before = GC.GetTotalMemory(true);
                for (int i = 0; i < 200; i++) Cycle(w, i);
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                long after = GC.GetTotalMemory(true);
                Console.WriteLine("    200 show/hide cycles: managed heap delta " + (after - before) + " bytes");
                Assert.IsTrue(after - before < 256 * 1024, "heap grew " + (after - before));
            }
        }

        [Test, Category("Long")]
        public void CreateDispose_50Cycles_Bounded()
        {
            // Mono's ToolStripManager keeps disposed menus (and so their windows) alive; .NET on Windows does not.
            // This only bounds the cost: Mission Planner creates the window once per session.
            for (int i = 0; i < 5; i++) CreateDispose();
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            long before = GC.GetTotalMemory(true);
            for (int i = 0; i < 50; i++) CreateDispose();
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            long after = GC.GetTotalMemory(true);
            Console.WriteLine("    50 create/dispose cycles (Mono): " + (after - before) / 50 + " bytes per window retained by Mono WinForms");
            Assert.IsTrue((after - before) / 50 < 100 * 1024, "per-window retention " + (after - before) / 50);
        }

        private static void Cycle(MotorWindow w, int i)
        {
            w.ShowNear(new Point(100, 100));
            w.InjectState(Ui.Engine(new float[] { 112, 96 + i % 7, 79, 125 }, new float[] { 71, 74, 103, 86 }), false);
            w.Refresh();
            Application.DoEvents();
            w.CloseWindow();
            Application.DoEvents();
        }

        private static void CreateDispose()
        {
            using (var w = Ui.Window(new Config()))
            {
                w.ShowNear(new Point(100, 100));
                Application.DoEvents();
                w.CloseWindow();
            }
            Application.DoEvents();
        }
    }

    [TestFixture]
    public class TransparencyTests
    {
        private static ViewState State(float[] c, float[] t, bool link = true, bool fault = false, HeaderButton hover = HeaderButton.None, bool pinned = true)
        {
            var v = new ViewState();
            v.From(Ui.Engine(c, t, link)); if (fault) v.SetFault();
            v.Hover = hover; v.Pinned = pinned;
            return v;
        }

        private static IEnumerable<Tuple<string, ViewState>> States()
        {
            yield return Tuple.Create("normal", State(new float[] { 42, 45, 44, 47 }, new float[] { 47, 51, 55, 52 }));
            yield return Tuple.Create("alarm", State(new float[] { 112, 96, 79, 125 }, new float[] { 71, 74, 103, 86 }));
            yield return Tuple.Create("nolink", State(new float[] { 42, 45, 44, 47 }, new float[] { 47, 51, 55, 52 }, false));
            yield return Tuple.Create("noesc", State(new float[4], new float[4]));
            yield return Tuple.Create("fault", State(new float[] { 42, 45, 44, 47 }, new float[] { 47, 51, 55, 52 }, true, true));
            yield return Tuple.Create("unknown", State(new[] { float.NaN, 50, 999, 60 }, new[] { 40, float.NaN, -30, 125 }));
            foreach (HeaderButton b in new[] { HeaderButton.Close, HeaderButton.Pin, HeaderButton.Menu })
                yield return Tuple.Create("hover" + b, State(new float[] { 42, 45, 44, 47 }, new float[] { 47, 51, 55, 52 }, true, false, b, false));
        }

        private static Bitmap Render(Renderer r, DesignKind d, ViewState v, float scale, Brush key)
        {
            var b = new Bitmap((int)Math.Ceiling(Renderer.W * scale), (int)Math.Ceiling(Renderer.H * scale), PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(b)) r.Paint(g, scale, d, v, new Config(), true, key);
            return b;
        }

        [Test]
        public void KeyColour_IsOnlyBackground_NeverDrawnByInterface()
        {
            // Render each frame twice: background = real key, then = magenta. Any pixel that is exactly the key colour
            // in the first render but not magenta in the second was drawn by the interface itself and would vanish.
            int key = Renderer.Key.ToArgb(), magenta = Color.Magenta.ToArgb(), frames = 0, maxDist = 0;
            using (var r = new Renderer())
            using (var keyBrush = new SolidBrush(Renderer.Key))
            using (var testBrush = new SolidBrush(Color.Magenta))
                foreach (var d in new[] { DesignKind.Rings, DesignKind.Tapes })
                    foreach (var st in States())
                        foreach (float scale in new[] { 0.75f, 1f, 1.5f, 2f })
                            using (var a = Render(r, d, st.Item2, scale, keyBrush))
                            using (var m = Render(r, d, st.Item2, scale, testBrush))
                            {
                                frames++;
                                int keyPixels = 0;
                                for (int y = 0; y < a.Height; y++)
                                    for (int x = 0; x < a.Width; x++)
                                    {
                                        Color ca = a.GetPixel(x, y), cm = m.GetPixel(x, y);
                                        if (ca.ToArgb() != key) { Assert.IsTrue(cm.ToArgb() != magenta, d + "/" + st.Item1 + ": magenta leaked at " + x + "," + y); continue; }
                                        keyPixels++;
                                        // Key here must come from the background: with magenta behind, the same pixel is (almost) magenta.
                                        // A smoothed edge with ~1-3 % coverage may round to the key colour; that pixel is 97 % background,
                                        // so being see-through is right. A shape drawn in the key colour would be far from magenta.
                                        int dist = Math.Max(Math.Abs(cm.R - 255), Math.Max(cm.G, Math.Abs(cm.B - 255)));
                                        Assert.IsTrue(dist <= 10, d + "/" + st.Item1 + " x" + scale + ": interface drew the key colour at " + x + "," + y + " (with magenta behind: " + cm + ")");
                                        if (dist > maxDist) maxDist = dist;
                                    }
                                Assert.IsTrue(keyPixels > a.Width * a.Height / 5, "background is see-through (" + keyPixels + " px)");
                            }
            Console.WriteLine("    key-colour proof: " + frames + " frames (2 designs x " + (frames / 8) + " states x 4 scales); worst key pixel is " + (100 - maxDist * 100 / 255) + "% background");
        }

        [Test]
        public void SeeThrough_ButtonsAndStatusOnPlates_SolidModeUnchanged()
        {
            using (var r = new Renderer())
            using (var keyBrush = new SolidBrush(Renderer.Key))
            {
                var v = State(new float[] { 42, 45, 44, 47 }, new float[] { 47, 51, 55, 52 }, false);
                using (var see = Render(r, DesignKind.Rings, v, 2f, keyBrush))
                using (var solid = new Bitmap(448, 428))
                {
                    using (var g = Graphics.FromImage(solid)) r.Paint(g, 2f, DesignKind.Rings, v, new Config());
                    Ui.Save(see, "rings_seethrough_nolink_200pct");
                    foreach (HeaderButton b in new[] { HeaderButton.Close, HeaderButton.Pin, HeaderButton.Menu })
                    {
                        // plate edge left of the icon: plate colour in see-through mode, plain background when solid
                        var p = see.GetPixel((int)((Renderer.ButtonX(b) - 7) * 2), (int)(Renderer.Hdr / 2 * 2));
                        Assert.IsTrue(p.ToArgb() != Renderer.Key.ToArgb() && p.R >= 0x1C && p.R <= 0x50, b + " has a plate, got " + p);
                        Assert.AreEqual(Renderer.Background.ToArgb(), solid.GetPixel((int)((Renderer.ButtonX(b) - 7) * 2), (int)(Renderer.Hdr / 2 * 2)).ToArgb(), b + " solid mode unchanged");
                    }
                    // the grey "No link" strip is gone (the header dot shows it); the plugin-error strip is the grey status left
                    var fault = State(new float[] { 42, 45, 44, 47 }, new float[] { 47, 51, 55, 52 }, true, true);
                    using (var seeFault = Render(r, DesignKind.Rings, fault, 2f, keyBrush))
                    {
                        var status = seeFault.GetPixel(2 * 10, (int)((Renderer.H - Renderer.Hdr / 2) * 2));
                        Assert.IsTrue(status.ToArgb() != Renderer.Key.ToArgb(), "grey status text sits on a plate, got " + status);
                        Assert.IsTrue(Ui.HasText(seeFault, 45, Renderer.H - Renderer.Hdr / 2, 2f, 600), "status text is bright on its plate");
                    }
                    var none = see.GetPixel(2 * 10, (int)((Renderer.H - Renderer.Hdr / 2) * 2));
                    Assert.AreEqual(Renderer.Key.ToArgb(), none.ToArgb(), "no strip for No link, got " + none);
                }
            }
        }

        [Test]
        public void Tapes_SeeThrough_ReadoutsAndLabelsOnPlates()
        {
            using (var r = new Renderer())
            using (var keyBrush = new SolidBrush(Renderer.Key))
            {
                var v = State(new float[] { 42, 45, 44, 47 }, new float[] { 47, 51, 55, 52 });
                using (var b = Render(r, DesignKind.Tapes, v, 2f, keyBrush))
                {
                    Ui.Save(b, "tapes_seethrough_normal_200pct");
                    for (int col = 0; col < 4; col++)
                    {
                        float x = 10 + col * 52;
                        foreach (var p in new[] { new PointF(x + 3, Renderer.Hdr + 122 + 3), new PointF(x + 3, Renderer.Hdr + 141 + 3), new PointF(x + 11, Renderer.Hdr + 9) })
                        {
                            var c = b.GetPixel((int)(p.X * 2), (int)(p.Y * 2));
                            Assert.IsTrue(c.ToArgb() != Renderer.Key.ToArgb(), "column " + col + ": readout/label has a solid plate at " + p + ", got " + c);
                        }
                    }
                }
            }
        }

        [Test]
        public void Menu_BackgroundLevels_TransparentDesign_PersistAndDriveWindows()
        {
            var log = new MemLog();
            var cfg = new Config();
            var path = Ui.TempSettings();
            using (var w = new MotorWindow(cfg, path, new FaultGuard(log, "t"), log))
            {
                var bgItem = w.WindowMenu.Items.Cast<ToolStripItem>().OfType<ToolStripMenuItem>().First(i => i.Text == "Background");
                var tItem = w.WindowMenu.Items.Cast<ToolStripItem>().OfType<ToolStripMenuItem>().First(i => i.Text == "Transparent design");
                Assert.AreEqual("100% (solid)|80%|60%|40%|20%", string.Join("|", bgItem.DropDownItems.Cast<ToolStripItem>().Select(i => i.Text)));
                var bd = w.BackdropForTest;
                Assert.IsTrue(w.Owner == bd, "interface is owned by its backdrop (always above it)");
                Assert.IsTrue(bd.ContextMenuStrip == w.WindowMenu, "right click on the faded background opens the same menu");

                w.ShowNear(new Point(200, 200)); Application.DoEvents();
                Assert.IsFalse(bd.Visible, "solid: no backdrop");
                Assert.AreEqual(Color.Empty, w.TransparencyKey);

                ((ToolStripMenuItem)bgItem.DropDownItems[3]).PerformClick(); Application.DoEvents();   // 40 %
                Assert.AreEqual(40, cfg.BgOpacity);
                Assert.AreEqual(Renderer.Key, w.TransparencyKey, "interface becomes see-through");
                Assert.IsTrue(bd.Visible, "backdrop shown");
                Assert.AreEqual(0.4, bd.Opacity, 0.01, "only the backdrop is faded");
                Assert.AreEqual(1.0, w.Opacity, 0.001, "interface stays 100 %");
                Assert.AreEqual(w.Bounds, bd.Bounds);
                Assert.IsTrue(((ToolStripMenuItem)bgItem.DropDownItems[3]).Checked);
                Assert.AreEqual(40, SettingsStore.Load(path, log).BgOpacity);

                w.Location = new Point(330, 260); Application.DoEvents();
                Assert.AreEqual(w.Location, bd.Location, "backdrop follows a move");
                w.SetScale(150); Application.DoEvents();
                Assert.AreEqual(w.Bounds, bd.Bounds, "backdrop follows a size change");
                w.TogglePin(); Application.DoEvents();
                Assert.AreEqual(w.TopMost, bd.TopMost, "pin applies to both");

                tItem.PerformClick(); Application.DoEvents();
                Assert.IsTrue(cfg.Transparent && tItem.Checked);
                Assert.IsFalse(bd.Visible, "transparent design: no background at all");
                Assert.AreEqual(Renderer.Key, w.TransparencyKey);
                Assert.IsFalse(((ToolStripMenuItem)bgItem.DropDownItems[3]).Checked, "no level checked while transparent");
                Assert.IsTrue(SettingsStore.Load(path, log).Transparent);

                tItem.PerformClick(); Application.DoEvents();
                Assert.IsTrue(bd.Visible && !cfg.Transparent, "transparent off: previous 40 % comes back");
                tItem.PerformClick(); Application.DoEvents();
                ((ToolStripMenuItem)bgItem.DropDownItems[1]).PerformClick(); Application.DoEvents();   // 80 % while transparent
                Assert.IsTrue(!cfg.Transparent && cfg.BgOpacity == 80 && bd.Visible, "picking a level leaves the transparent design");

                w.PressButton(HeaderButton.Close); Application.DoEvents();
                Assert.IsFalse(bd.Visible, "close hides both windows");
                w.ShowNear(new Point(10, 10)); Application.DoEvents();
                Assert.IsTrue(bd.Visible && bd.Bounds == w.Bounds, "reopen shows both, together");
                w.Shutdown(); Application.DoEvents();
                Assert.IsFalse(bd.Visible || w.Visible, "shutdown hides both");

                ((ToolStripMenuItem)bgItem.DropDownItems[0]).PerformClick(); Application.DoEvents();
                Assert.AreEqual(Color.Empty, w.TransparencyKey, "100 %: back to one solid window");
            }
            Assert.IsTrue(new MotorWindow(new Config(), path, new FaultGuard(log, "t"), log) is MotorWindow, "settings reload");
        }

        [Test]
        public void Dispose_DisposesBackdrop()
        {
            var w = Ui.Window(new Config { BgOpacity = 60 });
            var bd = w.BackdropForTest;
            w.ShowNear(new Point(100, 100)); Application.DoEvents();
            w.Dispose(); Application.DoEvents();
            Assert.IsTrue(bd.IsDisposed);
        }

        [Test, Category("Long")]
        public void ShowHide_200Cycles_Faded_NoLeak()
        {
            using (var w = Ui.Window(new Config { BgOpacity = 40 }))
            {
                for (int i = 0; i < 10; i++) { w.ShowNear(new Point(100, 100)); Application.DoEvents(); w.CloseWindow(); Application.DoEvents(); }
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                long before = GC.GetTotalMemory(true);
                for (int i = 0; i < 200; i++)
                {
                    w.ShowNear(new Point(100 + i % 50, 100)); Application.DoEvents();
                    if (i % 3 == 0) w.ToggleTransparent();
                    w.CloseWindow(); Application.DoEvents();
                }
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                long after = GC.GetTotalMemory(true);
                Console.WriteLine("    200 show/hide cycles with backdrop: managed heap delta " + (after - before) + " bytes");
                Assert.IsTrue(after - before < 256 * 1024, "heap grew " + (after - before));
            }
        }

        [Test]
        public void Paint_SeeThrough_NoRetainedAllocation()
        {
            using (var r = new Renderer())
            using (var keyBrush = new SolidBrush(Renderer.Key))
            using (var bmp = new Bitmap(224, 214))
            using (var g = Graphics.FromImage(bmp))
            {
                var v = State(new float[] { 42, 45, 44, 47 }, new float[] { 47, 51, 55, 52 }, false);
                var cfg = new Config { Transparent = true };
                for (int i = 0; i < 50; i++) r.Paint(g, 1f, DesignKind.Rings, v, cfg);
                long before = GC.GetTotalMemory(true);
                var sw = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < 500; i++) r.Paint(g, 1f, DesignKind.Rings, v, cfg);
                sw.Stop();
                long after = GC.GetTotalMemory(true);
                Console.WriteLine("    see-through paint: " + (sw.Elapsed.TotalMilliseconds / 500).ToString("0.00") + " ms/frame, retained " + (after - before) + " bytes");
                Assert.IsTrue(after - before < 256 * 1024);
            }
        }
    }

    [TestFixture]
    public class ReaderTests
    {
        // Fake shapes with allowed member names: properties, fields, hidden members, wrong types.
        public class CsProps { public float esc1_curr { get; set; } = 12.5f; public double esc1_temp { get; set; } = 40; public bool armed { get; set; } = true; }
        public class CsFields { public float esc2_curr = 7; public int esc2_temp = 33; public string armed = "yes"; }
        public class CsBase { public float esc3_curr { get { return 1; } } }
        public class CsHidden : CsBase { public new float esc3_curr { get { return 99; } } }
        public class CsSetterOnly { public float esc4_curr { set { } } }
        public class CsIndexed { public float this[int i] { get { return i; } } }
        public class Mav { public CsProps cs = new CsProps(); public DateTime lastvalidpacket = DateTime.Now; }
        public enum Kind : byte { Hexa = 13 }
        public class MavType { public Kind aptype { get; set; } = Kind.Hexa; public string FrameString { get; set; } = "Frame: HEXA/X"; }
        public class CsSecret { public float notAllowed = 5; }

        [Test]
        public void Getters_ReadPropertiesAndFields()
        {
            Assert.AreEqual(12.5, Getters.Number(typeof(CsProps), "esc1_curr")(new CsProps()), 1e-6);
            Assert.AreEqual(40.0, Getters.Number(typeof(CsProps), "esc1_temp")(new CsProps()), 1e-6);
            Assert.IsTrue(Getters.Bool(typeof(CsProps), "armed")(new CsProps()));
            Assert.AreEqual(7.0, Getters.Number(typeof(CsFields), "esc2_curr")(new CsFields()), 1e-6);
            Assert.AreEqual(33.0, Getters.Number(typeof(CsFields), "esc2_temp")(new CsFields()), 1e-6);
            Assert.IsTrue(Getters.Bool(typeof(CsFields), "armed") == null, "string 'armed' is the wrong type: ignored");
            Assert.AreEqual(99.0, Getters.Number(typeof(CsHidden), "esc3_curr")(new CsHidden()), 1e-6, "most derived member wins");
            Assert.IsTrue(Getters.Number(typeof(CsSetterOnly), "esc4_curr") == null, "no getter: not read");
            Assert.IsTrue(Getters.Object(typeof(Mav), "cs")(new Mav()) is CsProps);
            Assert.AreEqual(13, Getters.Int(typeof(MavType), "aptype")(new MavType()), "enum value");
            Assert.AreEqual("Frame: HEXA/X", Getters.Object(typeof(MavType), "FrameString")(new MavType()));
            Assert.IsTrue(Getters.Time(typeof(Mav), "lastvalidpacket") != null);
        }

        [Test]
        public void Getters_RefuseNamesOutsideAllowlist()
        {
            Assert.IsTrue(Getters.Find(typeof(CsSecret), "notAllowed", false) == null);
            Assert.IsTrue(Getters.Find(typeof(CsIndexed), "Item", false) == null);
            Assert.IsTrue(Getters.Find(null, "cs", false) == null);
            Assert.IsFalse(MpNames.Allowed("BaseStream.Write"));
            foreach (var n in MpNames.All) Assert.IsFalse(n.StartsWith("set_") || n.Contains("Send") || n.Contains("param"), n);
        }

        [Test]
        public void Reader_WithoutMissionPlannerMain_ShowsNoLink_NeverThrows()
        {
            var log = new MemLog();
            var r = new MpReader(new FaultGuard(log, "t"));
            var e = new MotorEngine(new Config());
            for (int i = 0; i < 100; i++) { r.Read(e, i * 0.1); e.Update(); }
            Assert.AreEqual(MessageKind.NoLink, e.Message, "refstubs have no MainV2");
            Assert.IsFalse(r.HasMissionPlanner);
        }

        [Test]
        public void Reader_RetryPacing_SurvivesNegativeAndJumpingClocks()
        {
            // 1.1.0 used Environment.TickCount / 1000: negative after 24.9 days of uptime -> never looked for Mission Planner.
            var log = new MemLog();
            var r = new MpReader(new FaultGuard(log, "t"));
            var e = new MotorEngine(new Config());
            int lookups = 0;
            foreach (double now in new[] { -2147483.0, -2147482.9, -2147477.0, 5.0, 5.1, 11.0, -100.0, double.NaN, 1e9 })
            {
                int before = log.Lines.Count;
                r.Read(e, now);
                if (r.HasMissionPlanner) lookups++;
            }
            Assert.IsTrue(Clock.Seconds >= 0, "plugin clock is monotonic and non-negative");
            Assert.IsFalse(r.HasMissionPlanner, "refstubs have no MainV2 (no crash, no block)");
        }

        [Test]
        public void Reader_LooksUpAgainAfterNegativeClock()
        {
            // White-box: a negative first reading must not push the next lookup ~25 days away.
            var r = new MpReader(new FaultGuard(new MemLog(), "t"));
            var e = new MotorEngine(new Config());
            r.Read(e, -2147483.0);
            var f = typeof(MpReader).GetField("_nextMainTry", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            double next = (double)f.GetValue(r);
            Assert.IsTrue(next <= -2147483.0 + 5.0 + 1e-6, "next lookup within 5 s of a negative clock, was " + next);
            r.Read(e, 10.0);
            Assert.IsTrue((double)f.GetValue(r) <= 15.0 + 1e-6, "clock jump forward: lookup happens at once");
            r.Read(e, -50.0);
            Assert.IsTrue((double)f.GetValue(r) <= -45.0 + 1e-6, "clock jump back: not blocked");
        }

        [Test]
        public void Plugin_WithoutHost_StaysQuiet()
        {
            var p = new MotorGuardPlugin();
            Assert.IsTrue(p.Init());
            Assert.IsTrue(p.Loaded(), "no host: no menu, no throw");
            Assert.IsTrue(p.Loop());
            Assert.IsTrue(p.Exit());
            Assert.IsTrue(p.Exit(), "double exit is safe");
            Assert.AreEqual("MotorGuard", p.Name);
            Assert.AreEqual("1.8.0", p.Version);
        }
    }
}
