// Two Mission Planner shapes for end-to-end tests:
//   SHAPE_RELEASE: comPort/MAV/lastvalidpacket/esc values/armed are properties; packet time on MAVLinkInterface; BaseStream.IsOpen present.
//   SHAPE_DEV:     static field comPort, MAV field, cs property, esc values are double fields, packet time on MAVState, no BaseStream.
// Every setter and event accessor counts a violation unless the test driver itself is writing.
using System;
using System.Reflection;
using System.Windows.Forms;

namespace MissionPlanner.Plugin
{
    public abstract class Plugin
    {
        public Assembly Assembly = null;
        public PluginHost Host { get; internal set; }
        public abstract string Name { get; }
        public abstract string Version { get; }
        public abstract string Author { get; }
        public virtual DateTime NextRun { get; set; }
        public virtual float loopratehz { get; set; }
        public abstract bool Init();
        public abstract bool Loaded();
        public virtual bool SetupUI(int gui = 0, object data = null) { return true; }
        public virtual bool Loop() { return true; }
        public abstract bool Exit();
    }

    public class PluginHost
    {
        internal ContextMenuStrip map = new ContextMenuStrip();
        public ContextMenuStrip FDMenuMap { get { return map; } }
        public ContextMenuStrip FPMenuMap { get { MissionPlanner.TestSupport.Driver.Violation("FPMenuMap read"); return null; } }
    }
}

namespace MissionPlanner
{
    using MissionPlanner.TestSupport;

    public interface ICommsSerial { bool IsOpen { get; } }

    public class SerialPort : ICommsSerial
    {
        public bool IsOpen { get { return Driver.Open; } set { Driver.Check("IsOpen"); } }
    }

    public class CurrentState
    {
#if SHAPE_RELEASE
        private float c1, c2, c3, c4, t1, t2, t3, t4; private bool arm;
        public float esc1_curr { get { return c1; } set { Driver.Check("esc1_curr"); c1 = value; } }
        public float esc2_curr { get { return c2; } set { Driver.Check("esc2_curr"); c2 = value; } }
        public float esc3_curr { get { return c3; } set { Driver.Check("esc3_curr"); c3 = value; } }
        public float esc4_curr { get { return c4; } set { Driver.Check("esc4_curr"); c4 = value; } }
        public float esc1_temp { get { return t1; } set { Driver.Check("esc1_temp"); t1 = value; } }
        public float esc2_temp { get { return t2; } set { Driver.Check("esc2_temp"); t2 = value; } }
        public float esc3_temp { get { return t3; } set { Driver.Check("esc3_temp"); t3 = value; } }
        public float esc4_temp { get { return t4; } set { Driver.Check("esc4_temp"); t4 = value; } }
        public bool armed { get { return arm; } set { Driver.Check("armed"); arm = value; } }
        private float v1, v2, v3, v4;
        public float esc1_volt { get { return v1; } set { Driver.Check("esc1_volt"); v1 = value; } }
        public float esc2_volt { get { return v2; } set { Driver.Check("esc2_volt"); v2 = value; } }
        public float esc3_volt { get { return v3; } set { Driver.Check("esc3_volt"); v3 = value; } }
        public float esc4_volt { get { return v4; } set { Driver.Check("esc4_volt"); v4 = value; } }
        private float x5, y5, z5;
        public float esc5_curr { get { return x5; } set { Driver.Check("esc5_curr"); x5 = value; } }
        public float esc5_temp { get { return y5; } set { Driver.Check("esc5_temp"); y5 = value; } }
        public float esc5_volt { get { return z5; } set { Driver.Check("esc5_volt"); z5 = value; } }
        private float x6, y6, z6;
        public float esc6_curr { get { return x6; } set { Driver.Check("esc6_curr"); x6 = value; } }
        public float esc6_temp { get { return y6; } set { Driver.Check("esc6_temp"); y6 = value; } }
        public float esc6_volt { get { return z6; } set { Driver.Check("esc6_volt"); z6 = value; } }
        private float x7, y7, z7;
        public float esc7_curr { get { return x7; } set { Driver.Check("esc7_curr"); x7 = value; } }
        public float esc7_temp { get { return y7; } set { Driver.Check("esc7_temp"); y7 = value; } }
        public float esc7_volt { get { return z7; } set { Driver.Check("esc7_volt"); z7 = value; } }
        private float x8, y8, z8;
        public float esc8_curr { get { return x8; } set { Driver.Check("esc8_curr"); x8 = value; } }
        public float esc8_temp { get { return y8; } set { Driver.Check("esc8_temp"); y8 = value; } }
        public float esc8_volt { get { return z8; } set { Driver.Check("esc8_volt"); z8 = value; } }
        public float esc1_rpm { get { Driver.Violation("rpm read"); return 0; } }
#else
        public double esc1_curr, esc2_curr, esc3_curr, esc4_curr, esc5_curr, esc6_curr, esc7_curr, esc8_curr;
        public double esc1_temp, esc2_temp, esc3_temp, esc4_temp, esc5_temp, esc6_temp, esc7_temp, esc8_temp;
        public double esc1_volt, esc2_volt, esc3_volt, esc4_volt, esc5_volt, esc6_volt, esc7_volt, esc8_volt;
        public bool armed;
#endif
        public float alt { get { Driver.Violation("alt read"); return 0; } }
        public event EventHandler Changed { add { Driver.Violation("event subscribe"); } remove { Driver.Violation("event unsubscribe"); } }
    }

    public enum MAV_TYPE : byte { GENERIC = 0, QUADROTOR = 2, HEXAROTOR = 13, OCTOROTOR = 14 }

    public class MAVState
    {
        // Real Mission Planner: both are set from packets (heartbeat, status text)
        private MAV_TYPE _aptype; private string _frame = "";
        public MAV_TYPE aptype { get { return _aptype; } set { Driver.Check("aptype"); _aptype = value; } }
        public string FrameString { get { return _frame; } set { Driver.Check("FrameString"); _frame = value; } }
#if SHAPE_RELEASE
        public CurrentState cs = new CurrentState();
        // Real Mission Planner: MAVlist[sysid, compid].lastvalidpacket = DateTime.UtcNow
        public DateTime lastvalidpacket { get { return Driver.PacketUtc; } set { Driver.Check("lastvalidpacket"); } }
#else
        private CurrentState _cs = new CurrentState();
        public CurrentState cs { get { return Driver.ThrowInCs ? throw new ObjectDisposedException("cs") : Driver.NullCs ? null : _cs; } }
        public DateTime lastvalidpacket { get { return Driver.PacketLocal; } }
#endif
    }

    public class MAVLinkInterface
    {
        private MAVState _mav = new MAVState();
#if SHAPE_RELEASE
        public MAVState MAV { get { if (Driver.ThrowInCs) throw new InvalidOperationException("MAV busy"); return Driver.NullCs ? null : _mav; } set { Driver.Check("MAV"); _mav = value; } }
        public ICommsSerial BaseStream { get { return Driver.Stream; } set { Driver.Check("BaseStream"); } }
#else
        public MAVState MAV { get { return _mav; } }
#endif
        public void sendPacket(object o) { Driver.Violation("sendPacket"); }
        public bool setParam(string n, double v) { Driver.Violation("setParam"); return false; }
        public event EventHandler OnPacketReceived { add { Driver.Violation("event subscribe"); } remove { } }
    }

    public class MainV2 : Form
    {
#if SHAPE_RELEASE
        private static MAVLinkInterface _com = new MAVLinkInterface();
        public static MAVLinkInterface comPort { get { return _com; } set { Driver.Check("comPort"); _com = value; } }
#else
        public static MAVLinkInterface comPort = new MAVLinkInterface();
#endif
    }
}

namespace MissionPlanner.TestSupport
{
    /// <summary>Same API in both shapes; the E2E host only talks to this.</summary>
    public static class Driver
    {
        internal static bool Writing;
        public static int Violations;
        public static string LastViolation = "";
        internal static bool Open = true;
        // Like real Mission Planner the stamp keeps moving while packets arrive: stamp = now - configured age.
        private static double _ageS = 0.05;
        internal static DateTime PacketUtc { get { return _ageS < 0 ? DateTime.MinValue : DateTime.UtcNow.AddSeconds(-_ageS); } }
        internal static DateTime PacketLocal { get { return _ageS < 0 ? DateTime.MinValue : DateTime.Now.AddSeconds(-_ageS); } }
        internal static ICommsSerial Stream = new SerialPort();
        public static bool NullCs, ThrowInCs;

        public static string Shape
        {
#if SHAPE_RELEASE
            get { return "release"; }
#else
            get { return "dev"; }
#endif
        }

        internal static void Check(string what) { if (!Writing) Violation("write " + what); }
        internal static void Violation(string what) { Violations++; LastViolation = what; }

        public static Plugin.PluginHost NewHost() { return new Plugin.PluginHost(); }
        public static void SetHost(Plugin.Plugin p, Plugin.PluginHost h) { p.Host = h; }
        public static void Connect(bool open) { Open = open; Stream = open ? new SerialPort() : null; }
        public static void PacketAge(double seconds) { _ageS = seconds; }

        public static void Esc(int i, float curr, float temp)
        {
            Writing = true;
            try
            {
                var cs = Cs();
#if SHAPE_RELEASE
                switch (i) { case 0: cs.esc1_curr = curr; cs.esc1_temp = temp; break; case 1: cs.esc2_curr = curr; cs.esc2_temp = temp; break; case 2: cs.esc3_curr = curr; cs.esc3_temp = temp; break; case 3: cs.esc4_curr = curr; cs.esc4_temp = temp; break; case 4: cs.esc5_curr = curr; cs.esc5_temp = temp; break; case 5: cs.esc6_curr = curr; cs.esc6_temp = temp; break; case 6: cs.esc7_curr = curr; cs.esc7_temp = temp; break; case 7: cs.esc8_curr = curr; cs.esc8_temp = temp; break; }
#else
                switch (i) { case 0: cs.esc1_curr = curr; cs.esc1_temp = temp; break; case 1: cs.esc2_curr = curr; cs.esc2_temp = temp; break; case 2: cs.esc3_curr = curr; cs.esc3_temp = temp; break; case 3: cs.esc4_curr = curr; cs.esc4_temp = temp; break; case 4: cs.esc5_curr = curr; cs.esc5_temp = temp; break; case 5: cs.esc6_curr = curr; cs.esc6_temp = temp; break; case 6: cs.esc7_curr = curr; cs.esc7_temp = temp; break; case 7: cs.esc8_curr = curr; cs.esc8_temp = temp; break; }
#endif
            }
            finally { Writing = false; }
        }

        public static void Volt(float v)
        {
            Writing = true;
            try { var cs = Cs(); cs.esc1_volt = v; cs.esc2_volt = v; cs.esc3_volt = v; cs.esc4_volt = v; }
            finally { Writing = false; }
        }

        /// <summary>Vehicle type from the heartbeat (2 quad, 13 hexa, 14 octo) and ArduPilot's frame text.</summary>
        public static void Vehicle(int type, string frame)
        {
            bool n = NullCs, t = ThrowInCs; NullCs = false; ThrowInCs = false;
            Writing = true;
            try { var m = MainV2.comPort.MAV; m.aptype = (MAV_TYPE)type; m.FrameString = frame; }
            finally { Writing = false; NullCs = n; ThrowInCs = t; }
        }

        public static void Armed(bool a) { Writing = true; try { Cs().armed = a; } finally { Writing = false; } }

        private static CurrentState Cs()
        {
            bool n = NullCs, t = ThrowInCs; NullCs = false; ThrowInCs = false;
            try { return MainV2.comPort.MAV.cs; } finally { NullCs = n; ThrowInCs = t; }
        }
    }
}
