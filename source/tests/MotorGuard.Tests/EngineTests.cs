using System;
using MotorGuard.Core;
using NUnit.Framework;

namespace MotorGuard.Tests
{
    internal static class Sim
    {
        public static MotorEngine Engine(Config c = null)
        {
            var e = new MotorEngine(c ?? new Config());
            e.SetLink(true, 0.05);
            e.SetArmed(true, false);
            return e;
        }

        public static void All(MotorEngine e, float curr, float temp)
        {
            for (int i = 0; i < 4; i++) e.SetMotor(i, curr, temp);
        }
    }

    [TestFixture]
    public class PacketAgeTests
    {
        // Fixed clocks: UTC 12:00:00, local = UTC+2 (Kyiv winter). Independent of the machine's time zone.
        private static readonly DateTime Utc = new DateTime(2026, 12, 17, 12, 0, 0, DateTimeKind.Utc);
        private static readonly DateTime Local = new DateTime(2026, 12, 17, 14, 0, 0, DateTimeKind.Local);

        [Test]
        public void MissionPlannerUtcStamp_InUtcPlus2_IsFresh()
        {
            // The 1.1.0 bug: Now - UtcNow stamp gave 7200 s in Kyiv -> permanent "No link".
            var stamp = new DateTime(2026, 12, 17, 11, 59, 59, 500, DateTimeKind.Utc);
            Assert.AreEqual(0.5, MotorEngine.PacketAgeSeconds(stamp, Utc, Local), 1e-6);
        }

        [Test]
        public void LocalStamp_UsesLocalClock()
        {
            var stamp = new DateTime(2026, 12, 17, 13, 59, 58, DateTimeKind.Local);
            Assert.AreEqual(2.0, MotorEngine.PacketAgeSeconds(stamp, Utc, Local), 1e-6);
        }

        [Test]
        public void UnspecifiedStamp_PicksCloserReading_BothOffsets()
        {
            Assert.AreEqual(1.0, MotorEngine.PacketAgeSeconds(new DateTime(2026, 12, 17, 11, 59, 59), Utc, Local), 1e-6, "UTC-like value");
            Assert.AreEqual(1.0, MotorEngine.PacketAgeSeconds(new DateTime(2026, 12, 17, 13, 59, 59), Utc, Local), 1e-6, "local-like value");
            var ny = new DateTime(2026, 12, 17, 7, 0, 0, DateTimeKind.Local); // UTC-5
            Assert.AreEqual(3.0, MotorEngine.PacketAgeSeconds(new DateTime(2026, 12, 17, 11, 59, 57, DateTimeKind.Utc), Utc, ny), 1e-6);
            Assert.AreEqual(3.0, MotorEngine.PacketAgeSeconds(new DateTime(2026, 12, 17, 11, 59, 57), Utc, ny), 1e-6);
        }

        [Test]
        public void NeverReceived_IsInfinite_FutureIsUnknown_OldIsOld()
        {
            Assert.IsTrue(double.IsPositiveInfinity(MotorEngine.PacketAgeSeconds(DateTime.MinValue, Utc, Local)));
            Assert.IsTrue(double.IsPositiveInfinity(MotorEngine.PacketAgeSeconds(new DateTime(1, 1, 1, 0, 0, 0, DateTimeKind.Utc), Utc, Local)));
            Assert.IsTrue(double.IsNaN(MotorEngine.PacketAgeSeconds(Utc.AddMinutes(10), Utc, Local)), "PC clock moved back");
            Assert.AreEqual(30.0, MotorEngine.PacketAgeSeconds(Utc.AddSeconds(-30), Utc, Local), 1e-6);
            Assert.AreEqual(-5.0, MotorEngine.PacketAgeSeconds(Utc.AddSeconds(5), Utc, Local), 1e-6, "small skew still counts as live");
        }

        [Test]
        public void EngineWithUtcStamp_IsLive()
        {
            var e = new MotorEngine(new Config());
            e.SetLink(true, MotorEngine.PacketAgeSeconds(DateTime.UtcNow.AddMilliseconds(-200), DateTime.UtcNow, DateTime.Now));
            Sim.All(e, 40, 40); e.Update();
            Assert.AreEqual(LinkState.Live, e.Link);
            Assert.AreEqual(MessageKind.None, e.Message);
        }
    }

    [TestFixture]
    public class EngineTests
    {
        [Test]
        public void Startup_IsNoLink()
        {
            var e = new MotorEngine(new Config());
            Assert.AreEqual(MessageKind.NoLink, e.Message);
            Assert.AreEqual(LinkState.NoLink, e.Link);
            Assert.IsTrue(float.IsNaN(e.Current(0)));
        }

        [Test]
        public void NormalFlight_NoMessage_NoMask()
        {
            var e = Sim.Engine(); Sim.All(e, 45, 50); e.Update();
            Assert.AreEqual(MessageKind.None, e.Message);
            Assert.AreEqual(0, e.AlarmMask);
            Assert.AreEqual(LinkState.Live, e.Link);
            Assert.AreEqual(45, e.Current(2), 0.001);
        }

        [Test]
        public void ExactlyAtLimit_IsNotAlarm()
        {
            var e = Sim.Engine(); Sim.All(e, 100, 100); e.Update();
            Assert.AreEqual(MessageKind.None, e.Message, "limits are strict: > 100");
            Assert.AreEqual(0, e.AlarmMask);
            Sim.All(e, 120, 50); e.Update();
            Assert.AreEqual(MessageKind.Overload, e.Message, "120 A exactly is overload, not thrust loss");
        }

        [Test]
        public void Overload_Immediate_OnlyThatMotorRed()
        {
            var e = Sim.Engine(); Sim.All(e, 50, 50);
            e.SetMotor(1, 100.1f, 60); e.Update();
            Assert.AreEqual(MessageKind.Overload, e.Message, "no debounce: first sample above raises");
            Assert.AreEqual(1 << 1, e.AlarmMask);
            Assert.AreEqual("Перегрузка", MotorEngine.MessageText(e.Message));
        }

        [Test]
        public void ClearsImmediately_NoHysteresis()
        {
            var e = Sim.Engine(); Sim.All(e, 50, 50);
            e.SetMotor(0, 110, 50); e.Update();
            Assert.AreEqual(MessageKind.Overload, e.Message);
            e.SetMotor(0, 99.9f, 50); e.Update();
            Assert.AreEqual(MessageKind.None, e.Message);
            Assert.AreEqual(0, e.AlarmMask);
        }

        [Test]
        public void EveryOverloadedMotor_GetsRedBackground()
        {
            var e = Sim.Engine(); Sim.All(e, 50, 50);
            e.SetMotor(0, 110, 60);   // overload
            e.SetMotor(2, 70, 105);   // overheat
            e.SetMotor(3, 130, 60);   // thrust loss
            e.Update();
            Assert.AreEqual((1 << 0) | (1 << 2) | (1 << 3), e.AlarmMask);
            Assert.IsFalse(e.MotorAlarm(1));
            Assert.AreEqual(MessageKind.ThrustLoss, e.Message, "highest priority wins");
        }

        [Test]
        public void Priority_ThrustLoss_Overheat_Overload()
        {
            var e = Sim.Engine(); Sim.All(e, 50, 50);
            e.SetMotor(0, 110, 50); e.SetMotor(1, 50, 110); e.Update();
            Assert.AreEqual(MessageKind.Overheat, e.Message, "overheat beats overload");
            e.SetMotor(2, 125, 50); e.Update();
            Assert.AreEqual(MessageKind.ThrustLoss, e.Message);
            Assert.AreEqual("Потеря тяги", MotorEngine.MessageText(MessageKind.ThrustLoss));
            Assert.AreEqual("Перегрев", MotorEngine.MessageText(MessageKind.Overheat));
        }

        [Test]
        public void ThrustLoss_AlsoCountsAsOverload()
        {
            var e = Sim.Engine(); Sim.All(e, 50, 50); e.SetMotor(3, 125, 50); e.Update();
            Assert.IsTrue(e.AlarmActive(3, AlarmKind.ThrustLoss));
            Assert.IsTrue(e.AlarmActive(3, AlarmKind.Overload));
        }

        [Test]
        public void LinkLost_KeepsValues_ClearsAlarms_ShowsNoLink()
        {
            var e = Sim.Engine(); Sim.All(e, 60, 70); e.SetMotor(0, 110, 70); e.Update();
            Assert.AreEqual(MessageKind.Overload, e.Message);
            e.SetLink(true, 6.0); Sim.All(e, 1, 1); e.Update();
            Assert.AreEqual(LinkState.Lost, e.Link);
            Assert.AreEqual(MessageKind.NoLink, e.Message);
            Assert.AreEqual(0, e.AlarmMask);
            Assert.AreEqual(60, e.Current(1), 0.001, "last value kept for greyed display");
            Assert.AreEqual("No link", MotorEngine.MessageText(e.Message));
        }

        [Test]
        public void NeverReceivedPacket_IsLost()
        {
            var e = Sim.Engine(); e.SetLink(true, double.PositiveInfinity); Sim.All(e, 50, 50); e.Update();
            Assert.AreEqual(LinkState.Lost, e.Link);
        }

        [Test]
        public void Reconnect_ShowsNewValuesAtOnce()
        {
            var e = Sim.Engine(); Sim.All(e, 60, 70); e.Update();
            e.SetLink(false, double.NaN); e.Update();
            Assert.AreEqual(MessageKind.NoLink, e.Message);
            e.SetLink(true, 0.1); Sim.All(e, 20, 30); e.Update();
            Assert.AreEqual(20, e.Current(0), 0.001);
            Assert.AreEqual(30, e.Temp(0), 0.001);
        }

        [Test]
        public void NoEscTelemetry_GreyStatus()
        {
            var e = Sim.Engine(); Sim.All(e, 0, 0); e.Update();
            Assert.AreEqual(MessageKind.NoEscData, e.Message);
            Assert.IsFalse(MotorEngine.IsRed(e.Message));
            Assert.AreEqual("No ESC data", MotorEngine.MessageText(e.Message));
            Sim.All(e, float.NaN, float.NaN); e.Update();
            Assert.AreEqual(MessageKind.NoEscData, e.Message);
            Sim.All(e, 0, 24); e.Update();
            Assert.AreEqual(MessageKind.None, e.Message);
        }

        [Test]
        public void Disarmed_ZeroCurrent_NoTemp_ButVoltage_IsNotNoEsc()
        {
            var e = Sim.Engine();
            for (int i = 0; i < 4; i++) e.SetMotor(i, 0, 0, 16.4f);
            e.Update();
            Assert.AreEqual(MessageKind.None, e.Message, "ESC voltage proves telemetry is present");
            for (int i = 0; i < 4; i++) e.SetMotor(i, 0, 0, float.NaN);
            e.Update();
            Assert.AreEqual(MessageKind.NoEscData, e.Message);
            for (int i = 0; i < 4; i++) e.SetMotor(i, 0, 0, -3f);
            e.Update();
            Assert.AreEqual(MessageKind.NoEscData, e.Message, "invalid voltage is not presence");
        }

        [Test]
        public void Arming_ResetsPeaks()
        {
            var e = Sim.Engine(); Sim.All(e, 90, 50); e.Update();
            Assert.AreEqual(90, e.Peak(0), 0.01);
            Sim.All(e, 30, 50); e.SetArmed(true, true); e.Update();
            Assert.AreEqual(30, e.Peak(0), 0.01);
            e.SetMotor(0, 70, 50); e.Update(); e.SetMotor(0, 40, 50); e.Update();
            Assert.AreEqual(70, e.Peak(0), 0.01);
            e.SetArmed(false, false); e.Update(); e.SetArmed(false, true); e.Update();
            Assert.AreEqual(70, e.Peak(0), 0.01, "unknown arm state never resets");
        }

        [Test]
        public void InvalidValues_ShowUnknown_NeverAlarm()
        {
            var e = Sim.Engine(); Sim.All(e, 50, 50);
            e.SetMotor(0, float.NaN, float.PositiveInfinity);
            e.SetMotor(1, 5000f, 999f);
            e.SetMotor(2, -50f, -100f);
            e.SetMotor(3, -2f, -10f);
            e.Update();
            Assert.IsTrue(float.IsNaN(e.Current(0)));
            Assert.IsTrue(float.IsNaN(e.Temp(1)));
            Assert.IsTrue(float.IsNaN(e.Current(2)));
            Assert.AreEqual(0, e.AlarmMask);
            Assert.AreEqual(0, e.Current(3), 0.001, "small negative current clamps to 0");
            Assert.AreEqual(-10, e.Temp(3), 0.001, "negative temperatures are real in winter");
        }

        [Test]
        public void BadIndices_Ignored()
        {
            var e = Sim.Engine();
            e.SetMotor(-1, 500, 500); e.SetMotor(4, 500, 500); e.SetMotor(int.MaxValue, 1, 1); e.Update();
            Assert.IsTrue(float.IsNaN(e.Current(9)));
            Assert.IsFalse(e.MotorAlarm(-3));
            Assert.IsFalse(e.AlarmActive(7, AlarmKind.Overheat));
            Assert.AreEqual(0, e.AlarmMask);
        }

        [Test]
        public void CustomThresholds_FromConfig()
        {
            var e = Sim.Engine(new Config { OverloadA = 60, ThrustLossA = 80, OverheatC = 70 });
            Sim.All(e, 65, 50); e.Update();
            Assert.AreEqual(MessageKind.Overload, e.Message);
        }
    }
}
