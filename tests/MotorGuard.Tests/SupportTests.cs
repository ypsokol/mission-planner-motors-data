using System;
using System.Collections.Generic;
using System.IO;
using MotorGuard.Core;
using NUnit.Framework;

namespace MotorGuard.Tests
{
    internal sealed class MemLog : ILogSink
    {
        public readonly List<string> Lines = new List<string>();
        public void Write(string line) { Lines.Add(line); }
    }

    [TestFixture]
    public class ConfigTests
    {
        [Test]
        public void Defaults_MatchPilotRules()
        {
            var c = Config.Parse(null, out int bad);
            Assert.AreEqual(0, bad);
            Assert.AreEqual(100.0, c.OverloadA);
            Assert.AreEqual(120.0, c.ThrustLossA);
            Assert.AreEqual(100.0, c.OverheatC);
            Assert.AreEqual(DesignKind.Rings, c.Design);
            Assert.IsTrue(c.Pinned);
        }

        [Test]
        public void Roundtrip_KeepsEverything()
        {
            var c = new Config { Design = DesignKind.Tapes, Pinned = false, Visible = true, BgOpacity = 40, Transparent = true, ScalePercent = 150, WindowX = -1200, WindowY = 300, OverloadA = 80.5, ThrustLossA = 99, OverheatC = 90 };
            var d = Config.Parse(c.Serialize(), out int bad);
            Assert.AreEqual(0, bad);
            Assert.AreEqual(c.Serialize(), d.Serialize());
            Assert.AreEqual(-1200, d.WindowX);
            Assert.IsTrue(d.Visible);
            Assert.AreEqual(40, d.BgOpacity);
            Assert.IsTrue(d.Transparent && d.SeeThrough);
            Assert.AreEqual(100, Config.Parse("bg_opacity=55", out _).BgOpacity, "only 100/80/60/40/20");
            Assert.IsFalse(Config.Parse(null, out _).SeeThrough, "default: solid");
            Assert.IsTrue(Config.Parse("bg_opacity=20", out _).SeeThrough);
            Assert.IsTrue(Config.Parse("visible=true", out _).Visible);
            Assert.IsFalse(Config.Parse("visible=0", out _).Visible);
            Assert.IsFalse(Config.Parse(null, out _).Visible, "first start: closed");
            Assert.IsFalse(Config.Parse("visible=maybe", out int bad2).Visible);
            Assert.AreEqual(1, bad2);
            // every flag key takes 1/0/true/false
            var f = Config.Parse("pinned=false\r\ntransparent=true", out int bad3);
            Assert.IsFalse(f.Pinned);
            Assert.IsTrue(f.Transparent);
            Assert.AreEqual(0, bad3);
            Config.Parse("pinned=yes", out int bad4);
            Assert.AreEqual(1, bad4);
            // frame type
            Assert.AreEqual(FrameKind.Auto, Config.Parse(null, out _).Frame, "default: auto");
            foreach (FrameKind k in Enum.GetValues(typeof(FrameKind)))
                Assert.AreEqual(k, Config.Parse(new Config { Frame = k }.Serialize(), out _).Frame);
            Assert.AreEqual(FrameKind.HexaX, Config.Parse("frame=HEXA_X", out _).Frame);
            Assert.AreEqual(75, Config.Parse("scale=75", out _).ScalePercent, "smallest size");
            Assert.AreEqual(FrameKind.Auto, Config.Parse("frame=2", out int badFrame).Frame);
            Assert.AreEqual(1, badFrame);
            // theme name and rounded corners
            Assert.AreEqual("", Config.Parse(null, out _).Theme, "default: no saved theme");
            Assert.IsTrue(Config.Parse(null, out _).Rounded, "default: rounded");
            var t = Config.Parse("theme=Night ops\r\nrounded=0", out int bad5);
            Assert.AreEqual("Night ops", t.Theme);
            Assert.IsFalse(t.Rounded);
            Assert.AreEqual(0, bad5);
            var t2 = Config.Parse(t.Serialize(), out _);
            Assert.AreEqual("Night ops", t2.Theme);
            Assert.IsFalse(t2.Rounded);
            Config.Parse("theme=C:\\evil", out int bad6);
            Assert.AreEqual(1, bad6);
            Assert.AreEqual("", Config.Parse("theme=" + new string('a', 40), out _).Theme, "too long: ignored");
        }

        [Test]
        public void Garbage_IsIgnored_ValuesClamped()
        {
            var text = "design=sideways\nscale=333\noverload_a=NaN\nthrust_loss_a=1e99\noverheat_c=-5\nnot a line\nlost_after_s=-9\nx=5\nzzz=1\n\0\0";
            var c = Config.Parse(text, out int bad);
            Assert.IsTrue(bad >= 3, "bad=" + bad);
            Assert.AreEqual(DesignKind.Rings, c.Design);
            Assert.AreEqual(100, c.ScalePercent);
            Assert.AreEqual(100.0, c.OverloadA);
            Assert.AreEqual(600.0, c.ThrustLossA);
            Assert.AreEqual(20.0, c.OverheatC);
            Assert.AreEqual(1.0, c.LostAfterS);
            Assert.AreEqual(Config.NoPosition, c.WindowX, "x without y is dropped");
        }

        [Test]
        public void HandEditedValues_CommaAndComment_Accepted_RejectedKeysLogged()
        {
            var c = Config.Parse("overload_a=80,5\nthrust_loss_a = 95 # my limit\nframe=x8         # auto, quad_x\nvisible=1   # open", out int bad);
            Assert.AreEqual(0, bad);
            Assert.AreEqual(80.5, c.OverloadA);
            Assert.AreEqual(95.0, c.ThrustLossA);
            Assert.AreEqual(FrameKind.X8, c.Frame);
            Assert.IsTrue(c.Visible);

            var path = Path.Combine(Path.GetTempPath(), "mg-test-" + Guid.NewGuid().ToString("N") + ".ini");
            var log = new MemLog();
            try
            {
                File.WriteAllText(path, "overload_a=eighty\noverload_a=80 A\nscale=big\njust text");
                SettingsStore.Load(path, log);
                Assert.AreEqual(1, log.Lines.Count);
                Assert.AreEqual("settings: ignored 4 bad line(s): overload_a, scale", log.Lines[0]);
            }
            finally { File.Delete(path); }
        }

        [Test]
        public void ThrustLossBelowOverload_IsFixed()
        {
            var c = Config.Parse("overload_a=110\nthrust_loss_a=90", out _);
            Assert.IsTrue(c.ThrustLossA > c.OverloadA);
        }

        [Test]
        public void HugeText_DoesNotHang()
        {
            var big = new string('x', 5 * 1024 * 1024);
            var c = Config.Parse(big, out _);
            Assert.AreEqual(100.0, c.OverloadA);
        }

        [Test]
        public void Store_SaveLoad_Atomic_AndCorruptTolerant()
        {
            var dir = Path.Combine(Path.GetTempPath(), "mg-test-" + Guid.NewGuid().ToString("N"));
            var path = Path.Combine(dir, "sub", "settings.ini");
            var log = new MemLog();
            try
            {
                var c = new Config { Design = DesignKind.Tapes, ScalePercent = 125 };
                Assert.IsTrue(SettingsStore.Save(path, c, log));
                Assert.IsTrue(SettingsStore.Save(path, c, log), "overwrite existing");
                Assert.IsFalse(File.Exists(path + ".tmp"));
                Assert.AreEqual(DesignKind.Tapes, SettingsStore.Load(path, log).Design);
                File.WriteAllBytes(path, new byte[] { 0xFF, 0xFE, 0x00, 0x01, 0x80 });
                Assert.AreEqual(DesignKind.Rings, SettingsStore.Load(path, log).Design);
                Assert.AreEqual(100.0, SettingsStore.Load(Path.Combine(dir, "missing.ini"), log).OverloadA);
                // directory in place of file: save fails cleanly
                var blocked = Path.Combine(dir, "blocked");
                Directory.CreateDirectory(blocked);
                Assert.IsFalse(SettingsStore.Save(blocked, c, log));
                Assert.IsTrue(log.Lines.Count > 0);
            }
            finally { try { Directory.Delete(dir, true); } catch { } }
        }
    }

    [TestFixture]
    public class SupportTests
    {
        [Test]
        public void NumberText_RoundsAndBounds()
        {
            Assert.AreEqual(100, NumberText.Round(99.5f));
            Assert.AreEqual(int.MinValue, NumberText.Round(float.NaN));
            Assert.AreEqual("—", NumberText.Of(int.MinValue));
            Assert.AreEqual("125", NumberText.Of(125));
            Assert.AreEqual("999", NumberText.Of(5000));
            Assert.AreEqual("104°", NumberText.Deg(104));
            Assert.AreEqual("-12°", NumberText.Deg(-12));
            Assert.AreEqual("-99°", NumberText.Deg(-500));
            Assert.IsTrue(ReferenceEquals(NumberText.Of(42), NumberText.Of(42)), "cached, no allocation");
        }

        [Test]
        public void FaultGuard_RateLimitsLog_CountsAll()
        {
            var log = new MemLog();
            var g = new FaultGuard(log, "T");
            for (int i = 0; i < 1000; i++) g.Report(1, "tick", new InvalidOperationException("x"));
            Assert.AreEqual(1000, g.Count(1));
            Assert.AreEqual(1000, g.Consecutive(1));
            Assert.IsTrue(log.Lines.Count <= 15, "lines " + log.Lines.Count);
            g.Ok(1);
            Assert.AreEqual(0, g.Consecutive(1));
            Assert.AreEqual(1, g.Report(99, null, null), "bad site and null exception tolerated");
        }

        [Test]
        public void FaultGuard_BrokenLog_NeverThrows()
        {
            var g = new FaultGuard(new ThrowingLog(), "T");
            g.Report(0, "x", new Exception());
            g.Info("hello");
            Assert.AreEqual(1, g.Total);
        }

        [Test]
        public void FileLog_RotatesAtCap()
        {
            var dir = Path.Combine(Path.GetTempPath(), "mg-log-" + Guid.NewGuid().ToString("N"));
            try
            {
                var log = new FileLog(Path.Combine(dir, "a.log"), 2000);
                for (int i = 0; i < 200; i++) log.Write("line " + i + " " + new string('z', 40));
                Assert.IsTrue(File.Exists(Path.Combine(dir, "a.log.1")));
                Assert.IsTrue(new FileInfo(Path.Combine(dir, "a.log")).Length < 4000);
                new FileLog("\0bad\0path").Write("never throws");
            }
            finally { try { Directory.Delete(dir, true); } catch { } }
        }

        private sealed class ThrowingLog : ILogSink
        {
            public void Write(string line) { throw new IOException("disk gone"); }
        }
    }

    [TestFixture]
    public class SoakTests
    {
        [Test, Category("Long")]
        public void HostileData_NeverThrows_InvariantsHold()
        {
            var rnd = new Random(12345);
            var e = new MotorEngine(new Config());
            float[] specials = { float.NaN, float.PositiveInfinity, float.NegativeInfinity, float.MaxValue, float.MinValue, float.Epsilon, -0f, 100f, 100.0001f, 120.0001f, 1e-30f };
            double[] ages = { double.NaN, double.PositiveInfinity, double.NegativeInfinity, -1, 0, 4.99, 5, 1e300 };
            for (int step = 0; step < 6000000; step++)
            {
                if (rnd.Next(50) == 0) e.SetLink(rnd.Next(4) != 0, rnd.Next(3) == 0 ? ages[rnd.Next(ages.Length)] : rnd.NextDouble() * 10 - 1);
                if (rnd.Next(100) == 0) e.SetArmed(rnd.Next(2) == 0, rnd.Next(2) == 0);
                if (rnd.Next(200) == 0) e.SetVehicle(rnd.Next(16), rnd.Next(2) == 0 ? "Frame: OCTAQUAD/X" : null);
                if (rnd.Next(100) == 0) e.SelectFrame((FrameKind)rnd.Next(5));
                for (int i = 0; i < 8; i++)
                {
                    float c = rnd.Next(20) == 0 ? specials[rnd.Next(specials.Length)] : (float)(rnd.NextDouble() * 160 - 10);
                    float tt = rnd.Next(20) == 0 ? specials[rnd.Next(specials.Length)] : (float)(rnd.NextDouble() * 140 - 20);
                    e.SetMotor(rnd.Next(10) == 0 ? rnd.Next(-3, 12) : i, c, tt);
                }
                e.Update();

                bool red = MotorEngine.IsRed(e.Message);
                if (red != (e.AlarmMask != 0)) throw new Exception("red message must match motor mask at step " + step);
                if (e.Link != LinkState.Live && (e.AlarmMask != 0 || e.Message != MessageKind.NoLink))
                    throw new Exception("no link must clear alarms at step " + step);
                if (e.AlarmMask >> e.Count != 0) throw new Exception("alarm on a motor the frame does not have at step " + step);
                for (int i = 0; i < 8; i++)
                {
                    float s = e.Current(i);
                    if (!float.IsNaN(s) && (s < 0 || s > MotorEngine.CurrentMax)) throw new Exception("current out of range " + s);
                    if (e.MotorAlarm(i) && !(e.Current(i) > 100 || e.Temp(i) > 100)) throw new Exception("alarm without cause at step " + step);
                }
            }
            Assert.IsTrue(true);
        }

        [Test, Category("Long")]
        public void Updates_DoNotAllocate()
        {
            var e = Sim.Engine(); Sim.All(e, 50, 50); e.Update();
            NumberText.Of(1);   // build the number table (about 130 KB, once per session) before measuring
            long before = GC.GetTotalMemory(true);   // collects, so count GCs only after it
            int gen0 = GC.CollectionCount(0);
            for (int i = 0; i < 1000000; i++)
            {
                e.SetMotor(i & 3, 90 + (i % 40), 80 + (i % 30));
                e.Update();
                var unused = NumberText.Of(NumberText.Round(e.Current(i & 3)));
            }
            long after = GC.GetTotalMemory(false);
            int gcs = GC.CollectionCount(0) - gen0;
            Console.WriteLine("    1M updates: heap delta " + (after - before) + " bytes, gen0 GCs " + gcs);
            Assert.IsTrue(after - before < 64 * 1024, "heap grew " + (after - before));
            Assert.AreEqual(0, gcs, "no GC during updates");
        }
    }
}
