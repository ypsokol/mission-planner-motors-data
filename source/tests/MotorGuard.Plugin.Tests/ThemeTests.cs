using System;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using MotorGuard.Core;
using MotorGuard.Plugin;
using NUnit.Framework;

namespace MotorGuard.Plugin.Tests
{
    [TestFixture]
    public class ThemeTests
    {
        private static readonly PropertyInfo[] ColourProperties =
            typeof(Palette).GetProperties().Where(p => p.PropertyType == typeof(Color)).ToArray();

        private static double Lum(Color c)
        {
            Func<int, double> ch = v => { double x = v / 255.0; return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); };
            return 0.2126 * ch(c.R) + 0.7152 * ch(c.G) + 0.0722 * ch(c.B);
        }

        private static double Contrast(Color a, Color b)
        {
            double x = Lum(a), y = Lum(b);
            return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
        }

        private static string C(double v) { return v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture); }

        [Test]
        public void EveryThemeSetsEveryColour()
        {
            Assert.IsTrue(ColourProperties.Length >= 25, "colour properties found by reflection: " + ColourProperties.Length);
            foreach (var p in Palettes.All)
                foreach (var prop in ColourProperties)
                    Assert.IsFalse(((Color)prop.GetValue(p, null)).IsEmpty, p.Name + "." + prop.Name + " is not set");
        }

        [Test]
        public void Names_AreUnique_Plain_AndFindFallsBackToDefault()
        {
            Assert.AreEqual(Palettes.All.Length, Palettes.All.Select(p => p.Name.ToLowerInvariant()).Distinct().Count());
            foreach (var p in Palettes.All) Assert.IsTrue(p.Name.All(ch => char.IsLetter(ch) || ch == ' ') && p.Name.Length <= 32, "settings accept this name: " + p.Name);
            Assert.AreEqual("Classic", Palettes.Default.Name, "the look before themes is the default");
            Assert.IsTrue(ReferenceEquals(Palettes.Find("night OPS"), Palettes.All.First(p => p.Name == "Night ops")), "any letter case");
            Assert.IsTrue(ReferenceEquals(Palettes.Find("  Ocean "), Palettes.All.First(p => p.Name == "Ocean")), "trimmed");
            Assert.IsTrue(ReferenceEquals(Palettes.Find("nope"), Palettes.Default));
            Assert.IsTrue(ReferenceEquals(Palettes.Find(null), Palettes.Default));
            Assert.IsTrue(ReferenceEquals(Palettes.Find(""), Palettes.Default));
        }

        [Test]
        public void ValuesAndStatuses_AreReadable_OnTheirSurfaces()
        {
            foreach (var p in Palettes.All)
            {
                Assert.IsTrue(Contrast(p.Value, p.Slate) >= 4.5, p.Name + " value on the ring: " + C(Contrast(p.Value, p.Slate)));
                foreach (var s in new[] { p.Green, p.Yellow, p.Red })
                    Assert.IsTrue(Contrast(s, p.Slate) >= 4.5, p.Name + " status colour " + s + " on the ring: " + C(Contrast(s, p.Slate)));
                Assert.IsTrue(Contrast(p.FooterText, p.Background) >= 4.0, p.Name + " grey text on the window: " + C(Contrast(p.FooterText, p.Background)));
                Assert.IsTrue(Contrast(Color.White, p.GpsBad) >= 4.5, p.Name + " white on the red strip: " + C(Contrast(Color.White, p.GpsBad)));
                Assert.IsTrue(Contrast(p.AlarmText, p.AlarmGlowTop) >= 4.5, p.Name + " text on the alarm glow: " + C(Contrast(p.AlarmText, p.AlarmGlowTop)));
            }
        }

        private static Color BackgroundPixel(MotorWindow w)
        {
            using (var b = Ui.Render(w)) return b.GetPixel(2, b.Height / 2);
        }

        [Test]
        public void Menu_Theme_ListsAllThemes_Switches_AndPersists()
        {
            var log = new MemLog();
            var cfg = new Config();
            var path = Ui.TempSettings();
            using (var w = new MotorWindow(cfg, path, new FaultGuard(log, "t"), log))
            {
                var theme = w.WindowMenu.Items.Cast<ToolStripItem>().OfType<ToolStripMenuItem>().First(i => i.Text == "Theme");
                Assert.AreEqual(string.Join("|", Palettes.All.Select(p => p.Name)), string.Join("|", theme.DropDownItems.Cast<ToolStripItem>().Select(i => i.Text)));
                Assert.IsTrue(((ToolStripMenuItem)theme.DropDownItems[0]).Checked, "Classic is ticked at first");
                Assert.AreEqual(Palettes.Default.Background.ToArgb(), BackgroundPixel(w).ToArgb());

                for (int i = 1; i < Palettes.All.Length; i++)
                {
                    ((ToolStripMenuItem)theme.DropDownItems[i]).PerformClick();
                    Assert.AreEqual(Palettes.All[i].Name, cfg.Theme);
                    Assert.AreEqual(Palettes.All[i].Background.ToArgb(), BackgroundPixel(w).ToArgb(), Palettes.All[i].Name + " repaints at once");
                    for (int k = 0; k < theme.DropDownItems.Count; k++) Assert.AreEqual(k == i, ((ToolStripMenuItem)theme.DropDownItems[k]).Checked, "tick follows the choice");
                }
                var saved = SettingsStore.Load(path, log);
                Assert.AreEqual(Palettes.All[Palettes.All.Length - 1].Name, saved.Theme);
                using (var w2 = new MotorWindow(saved, Ui.TempSettings(), new FaultGuard(log, "t"), log))
                    Assert.AreEqual(Palettes.All[Palettes.All.Length - 1].Background.ToArgb(), BackgroundPixel(w2).ToArgb(), "saved theme is used at start");
            }
        }

        [Test]
        public void UnknownSavedTheme_FallsBackToDefault()
        {
            using (var w = Ui.Window(new Config { Theme = "Nonexistent" }))
                Assert.AreEqual(Palettes.Default.Background.ToArgb(), BackgroundPixel(w).ToArgb());
        }

        [Test]
        public void ThemeSwitch_UsesOneRenderer_AndDisposesOldPaints()
        {
            using (var r = new Renderer())
            {
                var first = r.PaintsForTest;
                r.SetTheme(Palettes.All[2]);
                Assert.IsTrue(first.IsDisposed, "old paint objects are released");
                Assert.IsFalse(r.PaintsForTest.IsDisposed);
                Assert.IsTrue(ReferenceEquals(r.Theme, Palettes.All[2]));
                var same = r.PaintsForTest;
                r.SetTheme(Palettes.All[2]);
                Assert.IsTrue(ReferenceEquals(same, r.PaintsForTest), "same theme: nothing rebuilt");
            }
        }

        [Test]
        public void ThemeSwitch_50Times_NoRetainedMemory()
        {
            using (var w = Ui.Window(new Config()))
            {
                for (int i = 0; i < 10; i++) w.SetTheme(Palettes.All[i % Palettes.All.Length]);
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                long before = GC.GetTotalMemory(true);
                for (int i = 0; i < 50; i++) { w.SetTheme(Palettes.All[(i + 1) % Palettes.All.Length]); Ui.Render(w).Dispose(); }
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                long after = GC.GetTotalMemory(true);
                Console.WriteLine("    50 theme switches: managed heap delta " + (after - before) + " bytes");
                Assert.IsTrue(after - before < 256 * 1024, "heap grew " + (after - before));
            }
        }

        [Test]
        public void Menu_RoundedCorners_TogglesRegionOnBothWindows_AndPersists()
        {
            var log = new MemLog();
            var cfg = new Config();
            var path = Ui.TempSettings();
            using (var w = new MotorWindow(cfg, path, new FaultGuard(log, "t"), log))
            {
                var item = w.WindowMenu.Items.Cast<ToolStripItem>().OfType<ToolStripMenuItem>().First(i => i.Text == "Rounded corners");
                var bd = w.BackdropForTest;
                Assert.IsTrue(item.Checked);
                Assert.IsTrue(w.Region != null, "rounded by default");
                Assert.IsTrue(bd.Region != null);

                item.PerformClick();
                Assert.IsFalse(cfg.Rounded);
                Assert.IsFalse(item.Checked);
                Assert.IsTrue(w.Region == null, "square window");
                Assert.IsTrue(bd.Region == null, "square backdrop");
                Assert.IsFalse(SettingsStore.Load(path, log).Rounded);

                w.SetScale(150);
                Assert.IsTrue(w.Region == null, "a size change keeps the square shape");

                item.PerformClick();
                Assert.IsTrue(cfg.Rounded);
                Assert.IsTrue(w.Region != null);
                Assert.IsTrue(bd.Region != null);
            }
            using (var w = Ui.Window(new Config { Rounded = false }))
                Assert.IsTrue(w.Region == null, "saved square shape is used at start");
        }

        [Test]
        public void Previews_EveryTheme_BothDesigns()
        {
            foreach (var p in Palettes.All)
                foreach (var d in new[] { DesignKind.Rings, DesignKind.Tapes })
                    using (var w = Ui.Window(new Config { Theme = p.Name, Design = d }))
                    {
                        string stem = "theme_" + p.Name.Replace(' ', '_').ToLowerInvariant() + "_" + d.ToString().ToLowerInvariant();
                        w.InjectState(Ui.Engine(new float[] { 42, 45, 44, 47 }, new float[] { 47, 51, 55, 52 }), false);
                        using (var b = Ui.Render(w)) Ui.Save(b, stem + "_normal");
                        w.InjectState(Ui.Engine(new float[] { 112, 96, 79, 125 }, new float[] { 71, 74, 103, 86 }), false);
                        using (var b = Ui.Render(w)) Ui.Save(b, stem + "_alarm");
                        w.InjectState(Ui.Engine(new float[] { 42, 45, 44, 47 }, new float[] { 47, 51, 55, 52 }, false), false);
                        using (var b = Ui.Render(w)) Ui.Save(b, stem + "_nolink");
                    }
        }

        [Test, Category("Long")]
        public void KeyColour_IsOnlyBackground_InEveryTheme()
        {
            // Same proof as the Classic one: the interface never draws the see-through key colour in any theme.
            int key = Renderer.Key.ToArgb(), magenta = Color.Magenta.ToArgb();
            var states = new[]
            {
                Ui.Engine(new float[] { 42, 45, 44, 47 }, new float[] { 47, 51, 55, 52 }),
                Ui.Engine(new float[] { 112, 96, 79, 125 }, new float[] { 71, 74, 103, 86 }),
                Ui.Engine(new float[] { 42, 45, 44, 47 }, new float[] { 47, 51, 55, 52 }, false),
            };
            foreach (var p in Palettes.All)
            {
                int maxDist = 0;
                using (var r = new Renderer(p))
                using (var keyBrush = new SolidBrush(Renderer.Key))
                using (var testBrush = new SolidBrush(Color.Magenta))
                    foreach (var d in new[] { DesignKind.Rings, DesignKind.Tapes })
                        foreach (var e in states)
                            foreach (float scale in new[] { 1f, 2f })
                            {
                                var v = new ViewState();
                                v.From(e, false);
                                using (var a = Frame(r, d, v, scale, keyBrush))
                                using (var m = Frame(r, d, v, scale, testBrush))
                                    for (int y = 0; y < a.Height; y++)
                                        for (int x = 0; x < a.Width; x++)
                                        {
                                            Color ca = a.GetPixel(x, y), cm = m.GetPixel(x, y);
                                            if (ca.ToArgb() != key) { Assert.IsTrue(cm.ToArgb() != magenta, p.Name + ": magenta leaked at " + x + "," + y); continue; }
                                            // A near-black theme (High contrast: disc #111111 vs key #0B0C0E) lets an anti-aliased edge pixel of
                                            // up to ~15 % coverage round to the key colour; that pixel is see-through, which is harmless. A shape
                                            // drawn in the key colour would be ~255 away from magenta.
                                            int dist = Math.Max(Math.Abs(cm.R - 255), Math.Max(cm.G, Math.Abs(cm.B - 255)));
                                            maxDist = Math.Max(maxDist, dist);
                                            Assert.IsTrue(dist <= 40, p.Name + " " + d + " x" + scale + ": interface drew the key colour at " + x + "," + y + " (with magenta behind: " + cm + ")");
                                        }
                            }
                Console.WriteLine("    key-colour proof " + p.Name + ": worst key pixel " + maxDist + "/255 away from the background");
            }
        }

        private static Bitmap Frame(Renderer r, DesignKind d, ViewState v, float scale, Brush key)
        {
            var b = new Bitmap((int)Math.Ceiling(Renderer.W * scale), (int)Math.Ceiling(Renderer.H * scale), System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(b)) r.Paint(g, scale, d, v, new Config(), true, key);
            return b;
        }
    }
}
