using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using MotorGuard.Core;
using MotorGuard.Plugin;
using NUnit.Framework;

namespace MotorGuard.Plugin.Tests
{
    [TestFixture]
    public class ProfileUiTests
    {
        private static ToolStripMenuItem Copter(MotorWindow w) { return (ToolStripMenuItem)w.WindowMenu.Items[3]; }

        /// <summary>The submenu as the pilot sees it: only shown items, "*" = ticked.</summary>
        private static string Shown(MotorWindow w)
        {
            return string.Join("|", Copter(w).DropDownItems.OfType<ToolStripMenuItem>().Where(i => i.Available).Select(i => (i.Checked ? "*" : "") + i.Text));
        }

        private static void Click(MotorWindow w, string start)
        {
            Copter(w).DropDownItems.OfType<ToolStripMenuItem>().First(i => i.Available && i.Text.StartsWith(start)).PerformClick();
            Application.DoEvents();
        }

        private static void Fill(ProfileWindow p, string name, FrameKind frame, string over, string loss, string heat)
        {
            p.NameBox.Text = name; p.MotorsBox.SelectedIndex = (int)frame; p.OverloadBox.Text = over; p.ThrustLossBox.Text = loss; p.OverheatBox.Text = heat;
        }

        private static MotorWindow Open(Config cfg, string path, MemLog log = null)
        {
            log = log ?? new MemLog();
            var w = new MotorWindow(cfg, path, new FaultGuard(log, "t"), log);
            w.ShowNear(new Point(200, 200)); Application.DoEvents();
            return w;
        }

        [Test]
        public void New_Edit_Switch_Delete_SavedAndShownInMenu()
        {
            var log = new MemLog(); var cfg = new Config { ScalePercent = 75 }; var path = Ui.TempSettings();
            using (var w = Open(cfg, path, log))
            {
                Assert.AreEqual("*Default  (100 / 120 A, 100 °C)|Edit…|New…", Shown(w));
                Click(w, "New");
                var p = w.ProfileForTest;
                Assert.AreEqual("|0|100|120|100", p.NameBox.Text + "|" + p.MotorsBox.SelectedIndex + "|" + p.OverloadBox.Text + "|" + p.ThrustLossBox.Text + "|" + p.OverheatBox.Text, "starts from the current numbers");
                Assert.IsFalse(p.DeleteButton.Visible);
                Fill(p, "Hexa & Co", FrameKind.HexaX, "60", "72,5", "90");
                p.SaveButton.PerformClick(); Application.DoEvents();
                Assert.IsTrue(p.IsDisposed && w.ProfileForTest == null, "Save closes");
                Assert.AreEqual("Default  (100 / 120 A, 100 °C)|*Hexa && Co  (60 / 72.5 A, 90 °C)|Edit…|New…", Shown(w));
                Assert.AreEqual("Copter: Hexa && Co  (60 / 72.5 A, 90 °C)", Copter(w).Text);
                Assert.IsTrue(((ToolStripMenuItem)((ToolStripMenuItem)w.WindowMenu.Items[2]).DropDownItems[(int)FrameKind.HexaX]).Checked, "Motors menu follows");
                Assert.AreEqual(cfg.Serialize(), SettingsStore.Load(path, log).Serialize());

                Click(w, "Default");
                Assert.AreEqual(100.0, cfg.OverloadA); Assert.AreEqual(FrameKind.Auto, cfg.Frame);
                Assert.AreEqual("Default", SettingsStore.Load(path, log).Profile, "a switch is saved at once");
                w.SetFrame(FrameKind.X8);
                Click(w, "Hexa"); Click(w, "Default");
                Assert.AreEqual(FrameKind.X8, cfg.Frame, "the Motors menu belongs to the active copter");

                Click(w, "Edit"); p = w.ProfileForTest;
                Assert.IsTrue(p.DeleteButton.Visible && p.NameBox.Text == "Default" && p.MotorsBox.SelectedIndex == (int)FrameKind.X8);
                Fill(p, "Big one", FrameKind.X8, "150", "180", "95"); p.SaveButton.PerformClick(); Application.DoEvents();
                Assert.AreEqual("*Big one  (150 / 180 A, 95 °C)|Hexa && Co  (60 / 72.5 A, 90 °C)|Edit…|New…", Shown(w));

                Click(w, "Edit"); p = w.ProfileForTest;
                p.DeleteButton.PerformClick(); Application.DoEvents();
                Assert.AreEqual(2, cfg.Profiles().Length, "the first press only asks"); Assert.IsFalse(p.IsDisposed);
                p.DeleteButton.PerformClick(); Application.DoEvents();
                Assert.AreEqual("*Hexa && Co  (60 / 72.5 A, 90 °C)|Edit…|New…", Shown(w));
                Assert.AreEqual(1, SettingsStore.Load(path, log).Profiles().Length);
                Click(w, "Edit");
                Assert.IsFalse(w.ProfileForTest.DeleteButton.Visible, "the last copter cannot be deleted");
                Assert.AreEqual(75, cfg.ScalePercent);
                Assert.AreEqual(0, log.Lines.Count, string.Join("; ", log.Lines));
            }
        }

        [Test]
        public void WrongValue_KeepsWindowOpen_ChangesNothing_CancelToo()
        {
            var cfg = new Config();
            using (var w = Open(cfg, Ui.TempSettings()))
            {
                string before = cfg.Serialize();
                Click(w, "Edit"); var p = w.ProfileForTest;
                Fill(p, "Default", FrameKind.Auto, "80", "70", "90"); p.SaveButton.PerformClick(); Application.DoEvents();
                Assert.IsFalse(p.IsDisposed);
                Assert.AreEqual("Потеря тяги must be higher than Перегрузка", p.MessageForTest);
                using (var b = new Bitmap(p.Width, p.Height)) { p.DrawToBitmap(b, new Rectangle(Point.Empty, b.Size)); Ui.Save(b, "copter_window_error"); }
                Assert.AreEqual(before, cfg.Serialize());
                p.CloseButton.PerformClick(); Application.DoEvents();
                Assert.IsTrue(p.IsDisposed && w.ProfileForTest == null);
                Assert.AreEqual(before, cfg.Serialize());
            }
        }

        [Test]
        public void OneWindow_ClosesWithMainWindow_AndWhenTheCopterChanges()
        {
            var cfg = new Config();
            CopterProfile.Check("Quad", FrameKind.QuadX, "40", "48", "80", out CopterProfile quad);
            cfg.SaveProfile(quad, true);
            using (var w = Open(cfg, Ui.TempSettings()))
            {
                Click(w, "Edit"); var p = w.ProfileForTest;
                Assert.IsTrue(p.Visible && !p.Modal, "never blocks Mission Planner");
                Assert.IsTrue(Screen.FromControl(p).WorkingArea.Contains(p.Bounds), "fully on screen: " + p.Bounds);
                Click(w, "New");
                Assert.IsTrue(p.IsDisposed && !w.ProfileForTest.IsDisposed, "one at a time");
                // an open Edit window must never save the old copter's numbers over the new one
                p = w.ProfileForTest; Click(w, "Default"); Assert.IsTrue(p.IsDisposed, "switch");
                Click(w, "Edit"); p = w.ProfileForTest; w.SetFrame(FrameKind.OctoX); Application.DoEvents(); Assert.IsTrue(p.IsDisposed, "Motors menu");
                Click(w, "Edit"); p = w.ProfileForTest; w.CloseWindow(); Application.DoEvents(); Assert.IsTrue(p.IsDisposed, "close");
                w.ShowNear(new Point(200, 200)); Click(w, "Edit"); p = w.ProfileForTest; w.Shutdown(); Application.DoEvents(); Assert.IsTrue(p.IsDisposed, "shutdown");
                w.ShowNear(new Point(200, 200)); Click(w, "Edit"); p = w.ProfileForTest; w.Dispose(); Assert.IsTrue(p.IsDisposed, "dispose");
            }
        }

        [Test]
        public void Switch_ReachesTheEngine_LimitsAndMotorsInOneStep()
        {
            var cfg = new Config { Frame = FrameKind.QuadX };
            CopterProfile.Check("Hexa", FrameKind.HexaX, "60", "72", "90", out CopterProfile hexa);
            cfg.SaveProfile(hexa, true); cfg.SwitchTo("Default");
            using (var w = Open(cfg, Ui.TempSettings()))
            {
                var engine = new MotorEngine(cfg);
                var reader = new MpReader(new FaultGuard(new MemLog(), "t"));
                Func<float, float, string> tick = (amps, deg) =>
                {
                    w.PostData(reader, engine);   // takes the settings over; there is no Mission Planner here, so the sample itself is set below
                    engine.SetLink(true, 0.1); engine.SetArmed(true, true);
                    for (int i = 0; i < 8; i++) engine.SetMotor(i, 20, 30);
                    engine.SetMotor(5, amps, deg); engine.SetMotor(0, amps, deg); engine.Update();
                    return engine.Frame + " " + engine.Message + " " + engine.AlarmMask;
                };
                Assert.AreEqual("QuadX None 0", tick(65, 95));
                Click(w, "Hexa");
                Assert.AreEqual("HexaX Overload 33", tick(65, 30));
                Assert.AreEqual("HexaX ThrustLoss 33", tick(73, 30));
                Assert.AreEqual("HexaX Overheat 33", tick(20, 91));
                w.InjectState(engine, false);
                using (var b = Ui.Render(w)) Assert.IsTrue(Ui.IsAlarmRed(Ui.At(b, new PointF(Renderer.W - 14, b.Height / w.CurrentScale - 18), w.CurrentScale)), "red strip");
                Click(w, "Edit"); w.ProfileForTest.OverheatBox.Text = "110"; w.ProfileForTest.SaveButton.PerformClick(); Application.DoEvents();
                Assert.AreEqual("HexaX None 0", tick(20, 91), "an edit works at once");
                Click(w, "Default");
                Assert.AreEqual("QuadX None 0", tick(73, 91));
            }
        }

        [Test]
        public void FileCannotBeWritten_LimitsWork_AndTheWindowSaysSo()
        {
            var dir = Path.Combine(Path.GetTempPath(), "mg-ui-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            var cfg = new Config();
            using (var w = Open(cfg, dir))   // the path is a folder: every save fails
            {
                Click(w, "New"); var p = w.ProfileForTest;
                Fill(p, "Hexa", FrameKind.HexaX, "60", "72", "90"); p.SaveButton.PerformClick(); Application.DoEvents();
                Assert.AreEqual(60.0, cfg.OverloadA);
                Assert.IsFalse(p.IsDisposed);
                Assert.AreEqual("Active now, but not saved. See log.", p.MessageForTest);
                p.SaveButton.PerformClick(); Application.DoEvents();
                Assert.AreEqual(2, cfg.Profiles().Length, "a second try does not add it again");
                Assert.AreEqual("Active now, but not saved. See log.", p.MessageForTest);
            }
            Directory.Delete(dir, true);
        }

        [Test]
        public void TwentyCopters_AllInMenu_NewIsOff()
        {
            var cfg = new Config();
            for (int i = 1; i < CopterProfile.MaxCount; i++) { CopterProfile.Check("C" + i, FrameKind.Auto, "60", "72", "90", out CopterProfile p); cfg.SaveProfile(p, true); }
            using (var w = Open(cfg, Ui.TempSettings()))
            {
                Assert.AreEqual(CopterProfile.MaxCount + 2, Shown(w).Split('|').Length);
                Assert.IsFalse(Copter(w).DropDownItems.OfType<ToolStripMenuItem>().Last().Enabled, "New is off at the maximum");
                Click(w, "C12"); Assert.AreEqual("C12", cfg.Profile);
            }
        }

        [Test, Category("Long")]
        public void OpenClose_50Cycles_NoLeak_AndPictures()
        {
            var cfg = new Config { Frame = FrameKind.HexaX };
            CopterProfile.Check("Hexa 10\"", FrameKind.HexaX, "60", "72", "90", out CopterProfile hexa); cfg.SaveProfile(hexa, true);
            CopterProfile.Check("X8 heavy", FrameKind.X8, "120", "144", "100", out CopterProfile x8); cfg.SaveProfile(x8, true); cfg.SwitchTo("Hexa 10\"");
            using (var w = Open(cfg, Ui.TempSettings()))
            {
                Click(w, "Edit");
                var first = w.ProfileForTest;
                using (var b = new Bitmap(first.Width, first.Height)) { first.DrawToBitmap(b, new Rectangle(Point.Empty, b.Size)); Ui.Save(b, "copter_window"); }
                var dd = Copter(w).DropDown;
                w.WindowMenu.Show(new Point(100, 100)); Copter(w).ShowDropDown(); Application.DoEvents();
                using (var b = new Bitmap(dd.Width, dd.Height)) { dd.DrawToBitmap(b, new Rectangle(Point.Empty, b.Size)); Ui.Save(b, "copter_menu"); }
                using (var b = new Bitmap(w.WindowMenu.Width, w.WindowMenu.Height)) { w.WindowMenu.DrawToBitmap(b, new Rectangle(Point.Empty, b.Size)); Ui.Save(b, "window_menu"); }
                w.WindowMenu.Close(); Application.DoEvents();
                Action cycle = () => { Click(w, "Edit"); w.ProfileForTest.CloseButton.PerformClick(); Application.DoEvents(); };
                for (int i = 0; i < 10; i++) cycle();
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                long before = GC.GetTotalMemory(true);
                for (int i = 0; i < 50; i++) cycle();
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                long grew = GC.GetTotalMemory(true) - before;
                Console.WriteLine("    50 copter window cycles: managed heap delta " + grew + " bytes");
                Assert.IsTrue(grew < 128 * 1024, "heap grew " + grew);
            }
        }
    }
}
