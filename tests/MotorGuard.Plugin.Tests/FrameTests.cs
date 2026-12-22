using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Windows.Forms;
using MotorGuard.Core;
using MotorGuard.Plugin;
using NUnit.Framework;

namespace MotorGuard.Plugin.Tests
{
    /// <summary>6 and 8 motor frames in the Rings design, the Motors menu and the window size.</summary>
    [TestFixture]
    public class FrameTests
    {
        // Ring centres in window units, M1 first. Written by hand from ArduPilot's X motor order, not read from FrameLayout:
        // rings have no labels, so a wrong position would point the pilot at the wrong motor.
        private static readonly Dictionary<FrameKind, PointF[]> Centres = new Dictionary<FrameKind, PointF[]>
        {
            { FrameKind.HexaX, Points(184.9, 124.7, 39.1, 124.7, 75.6, 61.7, 148.4, 187.9, 148.4, 61.7, 75.6, 187.9) },
            { FrameKind.OctoX, Points(143.9, 57.4, 80.1, 211.6, 189.1, 102.6, 143.9, 211.6, 80.1, 57.4, 34.9, 166.4, 34.9, 102.6, 189.1, 166.4) },
            { FrameKind.X8, Points(192.9, 53.6, 31.1, 53.6, 31.1, 110.8, 192.9, 110.8, 84.1, 53.6, 139.9, 53.6, 139.9, 110.8, 84.1, 110.8) }
        };
        private static readonly Dictionary<FrameKind, int> Heights = new Dictionary<FrameKind, int>
        {
            { FrameKind.QuadX, 214 }, { FrameKind.HexaX, 252 }, { FrameKind.OctoX, 271 }, { FrameKind.X8, 167 }
        };

        private static PointF[] Points(params double[] xy)
        {
            return Enumerable.Range(0, xy.Length / 2).Select(i => new PointF((float)xy[2 * i], (float)xy[2 * i + 1])).ToArray();
        }

        private static MotorEngine Engine(FrameKind f, int alarmMask, bool link = true)
        {
            var e = new MotorEngine(new Config());
            e.SetLink(true, 0.1); e.SetArmed(true, true); e.SelectFrame(f);
            for (int i = 0; i < MotorEngine.MaxMotors; i++)
            {
                bool on = (alarmMask & (1 << i)) != 0;
                e.SetMotor(i, on && i % 2 == 0 ? 105 : 50, on && i % 2 == 1 ? 104 : 60);
            }
            e.Update();
            if (!link) { e.SetLink(false, 0.1); e.Update(); }
            return e;
        }

        private static ViewState State(FrameKind f, int mask, bool link = true)
        {
            var v = new ViewState();
            v.From(Engine(f, mask, link));
            return v;
        }

        private static Bitmap Draw(Renderer r, ViewState v, float scale, Brush key = null)
        {
            var b = new Bitmap((int)Math.Ceiling(Renderer.W * scale), (int)Math.Ceiling(Heights[v.Frame] * scale), PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(b))
                if (key == null) r.Paint(g, scale, DesignKind.Rings, v, new Config());
                else r.Paint(g, scale, DesignKind.Rings, v, new Config(), true, key);
            return b;
        }

        [Test]
        public void EveryMask_RedOnExactlyThoseRings()
        {
            using (var r = new Renderer())
                foreach (var f in Centres.Keys)
                {
                    var c = Centres[f];
                    foreach (float s in new[] { 0.75f, 1f })
                    for (int mask = 0; mask < 1 << c.Length; mask++)
                        using (var b = Draw(r, State(f, mask), s))
                        {
                            for (int m = 0; m < c.Length; m++)
                            {
                                var p = new PointF(c[m].X + 7, c[m].Y - 13);   // ring disc, clear of digits, arcs and the X8 mark
                                Assert.AreEqual((mask & (1 << m)) != 0, Ui.IsAlarmRed(Ui.At(b, p, s)), f + " x" + s + " mask " + mask + " M" + (m + 1) + ", pixel " + Ui.At(b, p, s));
                            }
                            Assert.AreEqual(mask != 0, Ui.IsAlarmRed(Ui.At(b, new PointF(204, Heights[f] - 11), s)), f + " x" + s + " mask " + mask + ": red strip at the bottom");
                        }
                }
        }

        [Test]
        public void Rings_InsideWindow_NoOverlap_ValuesDrawn()
        {
            using (var r = new Renderer())
                foreach (var f in Centres.Keys)
                {
                    var l = FrameLayout.All[(int)f];
                    Assert.AreEqual(Frames.Count(f), l.X.Length, f + " motors");
                    Assert.AreEqual(Heights[f], (int)l.Height, f + " height");
                    float edge = 37.5f * l.Scale;
                    var c = Centres[f];
                    for (int i = 0; i < c.Length; i++)
                    {
                        Assert.IsTrue(c[i].X - edge >= 4 && c[i].X + edge <= Renderer.W - 4, f + " M" + (i + 1) + " inside left/right");
                        Assert.IsTrue(c[i].Y - edge >= Renderer.Hdr && c[i].Y + edge <= Heights[f] - Renderer.Hdr, f + " M" + (i + 1) + " between header and strip");
                        for (int j = 0; j < i; j++)
                            Assert.IsTrue(Math.Sqrt(Math.Pow(c[i].X - c[j].X, 2) + Math.Pow(c[i].Y - c[j].Y, 2)) >= 2 * edge, f + " M" + (j + 1) + " and M" + (i + 1) + " overlap");
                    }
                    foreach (float s in new[] { 0.75f, 2f })
                    foreach (int mask in new[] { 0, 0x25 })
                        using (var b = Draw(r, State(f, mask), s))
                        {
                            Ui.Save(b, "rings_" + f + (mask == 0 ? "_normal" : "_alarm") + "_" + s * 100 + "pct");
                            for (int i = 0; i < c.Length; i++) Assert.IsTrue(Ui.HasText(b, c[i].X, c[i].Y - 2, s), f + " x" + s + " value of M" + (i + 1));
                        }
                }
        }

        [Test]
        public void Notification_BigText_InsideTheStrip_AtEverySize()
        {
            var alarms = new[] { Tuple.Create(125f, 60f), Tuple.Create(50f, 104f), Tuple.Create(105f, 60f) };   // the three red texts
            using (var r = new Renderer())
                foreach (var d in new[] { DesignKind.Rings, DesignKind.Tapes })
                    foreach (var f in Heights.Keys)
                        foreach (int pct in Config.AllowedScales)
                            for (int n = 0; n <= alarms.Length; n++)   // the last one is the grey plugin error
                            {
                                bool fault = n == alarms.Length;
                                var e = Engine(f, 0);
                                if (!fault) { e.SetMotor(0, alarms[n].Item1, alarms[n].Item2); e.Update(); }
                                var v = new ViewState(); v.From(e);
                                if (fault) v.SetFault();
                                float s = pct / 100f, h = Renderer.HeightOf(d, f);
                                using (var b = new Bitmap((int)Math.Ceiling(Renderer.W * s), (int)Math.Ceiling(h * s), PixelFormat.Format32bppArgb))
                                {
                                    using (var g = Graphics.FromImage(b)) r.Paint(g, s, d, v, new Config());
                                    float left = 999, top = 999, right = 0, bottom = 0;
                                    for (int y = (int)((h - 22) * s); y < b.Height; y++)
                                        for (int x = (int)(24 * s); x < b.Width; x++)   // right of the dot
                                        {
                                            var c = b.GetPixel(x, y);
                                            if (c.G < (fault ? 90 : 170)) continue;   // text only: the strip is red, the background black
                                            left = Math.Min(left, x / s); right = Math.Max(right, (x + 1) / s); top = Math.Min(top, y / s); bottom = Math.Max(bottom, (y + 1) / s);
                                        }
                                    string name = d + " " + f + " " + pct + "% " + (fault ? "fault" : e.Message.ToString()) + ": text " + left + ".." + right + " x " + top + ".." + bottom + " of " + h;
                                    Assert.IsTrue(bottom - top >= (fault ? 9 : 10), "big enough, " + name);
                                    Assert.IsTrue(top >= h - 18.7f && bottom <= h - 4 && left >= 25 && right <= Renderer.W - 12, "inside the strip, " + name);
                                    Assert.IsTrue(left <= 32, "text starts right after the dot, " + name);
                                    if (fault) continue;
                                    // the 1.7.0 strip: thin, small dot; only the letters are bigger
                                    Assert.IsTrue(Ui.At(b, new PointF(17, h - 13), s).G > 200, "white dot, " + name);
                                    Assert.IsTrue(!Ui.IsAlarmRed(Ui.At(b, new PointF(112, h - 21.3f), s)) && Ui.IsAlarmRed(Ui.At(b, new PointF(200, h - 12), s)), "thin strip, " + name);
                                    Assert.IsTrue(Math.Abs((top + bottom) / 2 - (h - 12)) < 1.7f, "text centred in height (tails and pixel rounding included), " + name);
                                }
                            }
        }

        [Test]
        public void X8_MarksTopUp_BottomDown()
        {
            using (var r = new Renderer())
            using (var b = Draw(r, State(FrameKind.X8, 0), 4f))
                for (int i = 0; i < 8; i++)
                {
                    // the wide side of the triangle is below the tip (top motor) or above it (bottom motor)
                    float s = 0.697f;
                    var c = Centres[FrameKind.X8][i];
                    Func<float, int> width = dy => Enumerable.Range(-20, 41).Count(dx => Ui.At(b, new PointF(c.X + dx * 0.25f, c.Y + dy * s), 4f).G > 100);
                    int upper = width(-20f), lower = width(-17f);
                    Assert.IsTrue(i < 4 ? lower > upper : upper > lower, "M" + (i + 1) + " mark, widths " + upper + "/" + lower);
                }
        }

        [Test]
        public void KeyColour_NeverDrawnByNewFrames_InAnyTheme()
        {
            int key = Renderer.Key.ToArgb(), magenta = Color.Magenta.ToArgb();
            foreach (var theme in Palettes.All)
                using (var r = new Renderer(theme))
                using (var keyBrush = new SolidBrush(Renderer.Key))
                using (var testBrush = new SolidBrush(Color.Magenta))
                    foreach (var f in Centres.Keys)
                        foreach (var v in new[] { State(f, 0), State(f, 0x25), State(f, 0, false) })
                            foreach (float scale in new[] { 0.75f, 1f, 2f })
                            {
                                int[] a = Pixels(r, v, scale, keyBrush), m = Pixels(r, v, scale, testBrush);
                                for (int i = 0; i < a.Length; i++)
                                {
                                    if (a[i] != key) { if (m[i] == magenta) Assert.IsTrue(false, theme.Name + " " + f + ": magenta leaked at pixel " + i); continue; }
                                    var cm = Color.FromArgb(m[i]);
                                    int dist = Math.Max(Math.Abs(cm.R - 255), Math.Max(cm.G, Math.Abs(cm.B - 255)));
                                    // same tolerance as ThemeTests: a faint smoothed edge of a near-black theme may round to the key colour
                                    if (dist > 40) Assert.IsTrue(false, theme.Name + " " + f + " x" + scale + ": interface drew the key colour at pixel " + i + " (" + cm + ")");
                                }
                            }
        }

        private static int[] Pixels(Renderer r, ViewState v, float scale, Brush key)
        {
            using (var b = Draw(r, v, scale, key))
            {
                var d = b.LockBits(new Rectangle(Point.Empty, b.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                var px = new int[b.Width * b.Height];
                System.Runtime.InteropServices.Marshal.Copy(d.Scan0, px, 0, px.Length);
                b.UnlockBits(d);
                return px;
            }
        }

        [Test]
        public void Paint_EveryFrame_TimeAndNoRetainedMemory()
        {
            using (var r = new Renderer())
            using (var bmp = new Bitmap(224, 271))
            using (var g = Graphics.FromImage(bmp))
                foreach (var f in Heights.Keys)
                {
                    var v = State(f, 0x25); var cfg = new Config();
                    for (int i = 0; i < 50; i++) r.Paint(g, 1f, DesignKind.Rings, v, cfg);
                    long before = GC.GetTotalMemory(true);
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    for (int i = 0; i < 500; i++) r.Paint(g, 1f, DesignKind.Rings, v, cfg);
                    sw.Stop();
                    long grew = GC.GetTotalMemory(true) - before;
                    Console.WriteLine("    paint " + f + ": " + (sw.Elapsed.TotalMilliseconds / 500).ToString("0.00") + " ms/frame, retained " + grew + " bytes");
                    Assert.IsTrue(grew < 256 * 1024, f + " retained memory grows: " + grew);
                }
        }

        [Test]
        public void WindowSize_FollowsFrameAndDesign_AtEverySize()
        {
            foreach (int pct in Config.AllowedScales)
                using (var w = Ui.Window(new Config { ScalePercent = pct, BgOpacity = 40 }))
                    foreach (var f in Heights.Keys)
                    {
                        w.InjectState(Engine(f, 0), false);
                        Assert.AreEqual(new Size((int)Math.Ceiling(Renderer.W * w.CurrentScale), (int)Math.Ceiling(Heights[f] * w.CurrentScale)), w.ClientSize, f + " " + pct + "%");
                        Assert.AreEqual(w.ClientSize, w.BackdropForTest.ClientSize, "backdrop too");
                        w.SetDesign(DesignKind.Tapes);
                        Assert.AreEqual((int)Math.Ceiling(214 * w.CurrentScale), w.ClientSize.Height, "Tapes never changes size");
                        w.SetDesign(DesignKind.Rings);
                    }
        }

        [Test]
        public void MotorsMenu_AutoAndManual_SavedAndApplied()
        {
            var log = new MemLog();
            var cfg = new Config();
            var path = Ui.TempSettings();
            var reader = new MpReader(new FaultGuard(log, "t"));
            var engine = new MotorEngine(cfg);
            engine.SetVehicle(13, "Frame: HEXA/X");   // a hexa is connected
            using (var w = new MotorWindow(cfg, path, new FaultGuard(log, "t"), log))
            {
                var items = ((ToolStripMenuItem)w.WindowMenu.Items[2]).DropDownItems.Cast<ToolStripMenuItem>().ToArray();
                Assert.AreEqual("Auto (from vehicle)|4 - Quad X|6 - Hexa X|8 - Octo X|8 - X8 coaxial", string.Join("|", items.Select(i => i.Text)));
                Assert.IsTrue(items[0].Checked, "Auto by default");
                w.ShowNear(new Point(200, 200));
                Action<FrameKind> tick = expect =>
                {
                    w.PostData(reader, engine); Application.DoEvents();
                    Assert.AreEqual(expect, engine.Frame);
                    Assert.AreEqual((int)Math.Ceiling(Heights[expect] * w.CurrentScale), w.ClientSize.Height, expect + " window height");
                };
                tick(FrameKind.HexaX);
                foreach (var f in new[] { FrameKind.X8, FrameKind.OctoX, FrameKind.QuadX, FrameKind.HexaX })
                {
                    items[(int)f].PerformClick();
                    Assert.AreEqual(f, SettingsStore.Load(path, log).Frame, "saved");
                    Assert.AreEqual(f.ToString(), string.Join(",", items.Where(i => i.Checked).Select(i => ((FrameKind)Array.IndexOf(items, i)).ToString())), "one tick");
                    tick(f);
                }
                items[(int)FrameKind.X8].PerformClick(); tick(FrameKind.X8);
                items[0].PerformClick(); tick(FrameKind.HexaX);
                Assert.IsTrue(items[0].Checked);
                w.CloseWindow();
            }
            using (var w = Ui.Window(new Config { Frame = FrameKind.OctoX }))
                Assert.AreEqual((int)Math.Ceiling(271 * w.CurrentScale), w.ClientSize.Height, "a saved frame has the right size from the start");
        }

        [Test]
        public void GrowingWindow_StaysOnScreen()
        {
            using (var w = Ui.Window(new Config()))
            {
                w.ShowNear(new Point(200, 200)); Application.DoEvents();
                var area = Screen.FromControl(w).WorkingArea;
                w.Location = new Point(area.Left + 50, area.Bottom - w.Height);
                w.InjectState(Engine(FrameKind.OctoX, 1), false); Application.DoEvents();
                Assert.IsTrue(area.Contains(w.Bounds), "red strip stays visible: " + w.Bounds + " in " + area);
                var p = w.Location = new Point(area.Left + 60, area.Top + 40);
                w.InjectState(Engine(FrameKind.HexaX, 0), false); Application.DoEvents();
                Assert.AreEqual(p, w.Location, "a window that fits does not move");
                w.Location = new Point(area.Left + 50, area.Bottom - w.Height);
                w.SetScale(200); Application.DoEvents();
                Assert.IsTrue(area.Contains(w.Bounds), "bigger size: red strip stays visible: " + w.Bounds + " in " + area);
                w.CloseWindow();
            }
        }
    }
}
