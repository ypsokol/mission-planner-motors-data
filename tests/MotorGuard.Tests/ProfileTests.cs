using System;
using System.IO;
using System.Linq;
using MotorGuard.Core;
using NUnit.Framework;

namespace MotorGuard.Tests
{
    [TestFixture]
    public class ProfileTests
    {
        private static CopterProfile Make(string name, string over = "60", string loss = "72", string heat = "90", FrameKind frame = FrameKind.HexaX)
        {
            string error = CopterProfile.Check(name, frame, over, loss, heat, out CopterProfile p);
            Assert.AreEqual(null, error, "valid profile " + name);
            return p;
        }

        private static string Names(Config c) { return string.Join("|", c.Profiles().Select(p => p.Name)); }

        [Test]
        public void OldFile_BecomesDefaultProfile_SameLimits()
        {
            var c = Config.Parse("frame=x8\noverload_a=80,5\nthrust_loss_a=95\noverheat_c=85", out int bad);
            Assert.AreEqual(0, bad);
            Assert.AreEqual("Default", c.Profile);
            Assert.AreEqual("Default", Names(c));
            Assert.AreEqual("80.5 / 95 A, 85 °C", c.Active.Limits);
            Assert.AreEqual(FrameKind.X8, c.Active.Frame);
        }

        [Test]
        public void TwentyProfiles_SaveAndLoad_Exactly()
        {
            var c = new Config();
            Assert.AreEqual(null, c.SaveProfile(Make("Гекса 10\" = №1 & Ко", "60.125", "72,5"), true));
            for (int i = 2; i < CopterProfile.MaxCount; i++)
                Assert.AreEqual(null, c.SaveProfile(Make("Copter " + i, (20 + i).ToString(), (120 + i).ToString(), "80", (FrameKind)(i % 5)), true));
            Assert.AreEqual(CopterProfile.MaxCount, c.Profiles().Length);
            Assert.AreEqual("20 copters at most", c.SaveProfile(Make("One more"), true));

            var d = Config.Parse(c.Serialize(), out int bad);
            Assert.AreEqual(0, bad);
            Assert.AreEqual(c.Serialize(), d.Serialize());
            Assert.AreEqual(c.Profile, d.Profile, "the active one stays active");
            for (int i = 0; i < CopterProfile.MaxCount; i++)
            {
                CopterProfile a = c.Profiles()[i], b = d.Profiles()[i];
                Assert.AreEqual(a.Name + a.Frame + a.Limits, b.Name + b.Frame + b.Limits);
            }
            Assert.IsTrue(d.SwitchTo("Гекса 10\" = №1 & Ко"));
            Assert.AreEqual(60.125, d.OverloadA);
            Assert.AreEqual(72.5, d.ThrustLossA);
        }

        [Test]
        public void WrongValues_AreNamed_NothingChanges()
        {
            Action<string, string, string, string, string> bad = (name, over, loss, heat, text) =>
            {
                string error = CopterProfile.Check(name, FrameKind.Auto, over, loss, heat, out CopterProfile p);
                Assert.AreEqual(text, error);
                Assert.IsTrue(p == null, "no profile from wrong values");
            };
            foreach (var v in new[] { "", " ", "abc", "4.9", "500.1", "-60", "NaN", "Infinity", "1e99", "60 A", "1,000,5", null })
                bad("X", v, "120", "90", "Перегрузка: 5 to 500 A");
            foreach (var v in new[] { "", "601", "NaN" }) bad("X", "60", v, "90", "Потеря тяги: 5 to 600 A");
            foreach (var v in new[] { "60", "59", "60.0001" }) bad("X", "60", v, "90", "Потеря тяги must be higher than Перегрузка");
            foreach (var v in new[] { "", "19", "201", "NaN" }) bad("X", "60", "72", v, "Перегрев: 20 to 200 °C");
            foreach (var v in new[] { "", "  ", null, "a|b", "a#b", "a\nb", new string('x', 25) }) bad(v, "60", "72", "90", "Name: 1 to 24 characters, without | and #");
            Assert.AreEqual("5 / 6 A, 20 °C", Make("a", "5", "6", "20").Limits);
            Assert.AreEqual("500 / 600 A, 200 °C", Make("a", "500", "600", "200").Limits);
            Assert.AreEqual("My copter", Make("  My copter ").Name);

            // a name that is taken: refused, and nothing changes
            var c = new Config();
            c.SaveProfile(Make("Hexa"), true);
            string before = c.Serialize();
            Assert.AreEqual("This name is already used", c.SaveProfile(Make("DEFAULT", "10", "20"), false));
            Assert.AreEqual("This name is already used", c.SaveProfile(Make("hexa", "10", "20"), true));
            Assert.AreEqual(before, c.Serialize());
            Assert.AreEqual(null, c.SaveProfile(Make("HEXA", "61"), false), "the active one may change the case of its own name");
        }

        [Test]
        public void SwitchEditDelete()
        {
            var c = new Config { Frame = FrameKind.X8, OverloadA = 110.25, ThrustLossA = 130, OverheatC = 95, ScalePercent = 75 };
            Assert.IsFalse(c.DeleteActive(), "the last profile stays");
            c.SaveProfile(Make("Small", "40", "48", "80", FrameKind.QuadX), true);
            Assert.AreEqual("Small", c.Profile, "a new profile becomes active");
            Assert.AreEqual("Default|Small", Names(c));
            Assert.AreEqual(75, c.ScalePercent, "looks are common to all copters");

            Assert.IsTrue(c.SwitchTo("Default"));
            Assert.AreEqual("110.25 / 130 A, 95 °C", c.Active.Limits);
            Assert.AreEqual(FrameKind.X8, c.Frame);
            Assert.IsFalse(c.SwitchTo("Default"), "already active");
            Assert.IsFalse(c.SwitchTo("nobody"));
            c.SwitchTo("Small");
            Assert.AreEqual("40 / 48 A, 80 °C", c.Active.Limits);

            var copy = c.Clone();   // what the engine holds
            c.SaveProfile(Make("Mini", "30", "36", "80", FrameKind.QuadX), false);
            Assert.AreEqual("Default|Mini", Names(c), "edit renames, it does not add");
            Assert.AreEqual("Default|Small", Names(copy), "an earlier copy is not touched");
            Assert.IsTrue(c.DeleteActive());
            Assert.AreEqual("Default", Names(c));
            Assert.AreEqual(110.25, c.OverloadA);
        }

        [Test]
        public void DamagedLines_AreSkippedAndLogged_RestLoads()
        {
            var good = "profile=Hexa\noverload_a=60\nthrust_loss_a=72\nsaved_profile=Quad|quad_x|40|48|80 # small one\n";
            var damaged = new[] { "Quad2|quad_x|40|48", "Quad3|plane|40|48|80", "Quad4|quad_x|abc|48|80", "Quad5|quad_x|50|40|80", "|quad_x|40|48|80", "quad|quad_x|41|48|80", "hexa|quad_x|41|48|80", "" };
            var c = Config.Parse(good + string.Concat(damaged.Select(d => "saved_profile=" + d + "\n")), out int bad, out string rejected);
            Assert.AreEqual(damaged.Length, bad);
            Assert.AreEqual("saved_profile", rejected);
            Assert.AreEqual("Hexa|Quad", Names(c));
            Assert.IsTrue(c.SwitchTo("Quad"));
            Assert.AreEqual("40 / 48 A, 80 °C", c.Active.Limits);

            // hand-typed digits beyond the file's precision must not make a profile that the next start refuses
            c = Config.Parse("overload_a=60.0001\nthrust_loss_a=60.0004\nsaved_profile=Quad|quad_x|40|48|80", out bad);
            c.SwitchTo("Quad");
            Assert.AreEqual("Default|Quad", Names(Config.Parse(c.Serialize(), out bad))); Assert.AreEqual(0, bad);

            // the active name may stand anywhere; a wrong one falls back
            Assert.AreEqual("Default", Config.Parse("profile=" + new string('x', 30), out bad, out rejected).Profile);
            Assert.AreEqual("profile", rejected);
            c = Config.Parse("saved_profile=Quad|quad_x|40|48|80\nprofile=Quad", out bad);
            Assert.AreEqual("Quad", Names(c)); Assert.AreEqual(1, bad);
            c = Config.Parse(string.Concat(Enumerable.Range(0, 50).Select(i => "saved_profile=P" + i + "|quad_x|40|48|80\n")), out bad);
            Assert.AreEqual(CopterProfile.MaxCount, c.Profiles().Length); Assert.AreEqual(31, bad);
        }
    }
}
