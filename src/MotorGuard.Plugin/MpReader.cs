using System;
using System.Linq.Expressions;
using System.Reflection;
using MotorGuard.Core;

namespace MotorGuard.Plugin
{
    /// <summary>
    /// The only Mission Planner members this plugin may read. Anything not listed here is never touched.
    /// Reads go through compiled getters (property getter or field load): no setters, no method calls,
    /// no boxing per read.
    /// </summary>
    internal static class MpNames
    {
        public const string Assembly = "MissionPlanner";
        public const string MainV2 = "MissionPlanner.MainV2";
        public const string ComPort = "comPort";
        public const string Mav = "MAV";
        public const string Cs = "cs";
        public const string LastValidPacket = "lastvalidpacket";
        public const string BaseStream = "BaseStream";
        public const string IsOpen = "IsOpen";
        public const string Armed = "armed";
        public const string VehicleType = "aptype";        // MAV_TYPE from the heartbeat
        public const string FrameText = "FrameString";     // "Frame: OCTAQUAD/X", sent by ArduPilot on connect
        public const string HostMapMenu = "FDMenuMap";

        public static readonly string[] Current = { "esc1_curr", "esc2_curr", "esc3_curr", "esc4_curr", "esc5_curr", "esc6_curr", "esc7_curr", "esc8_curr" };
        public static readonly string[] Temp = { "esc1_temp", "esc2_temp", "esc3_temp", "esc4_temp", "esc5_temp", "esc6_temp", "esc7_temp", "esc8_temp" };
        public static readonly string[] Volt = { "esc1_volt", "esc2_volt", "esc3_volt", "esc4_volt", "esc5_volt", "esc6_volt", "esc7_volt", "esc8_volt" };

        /// <summary>Every member the plugin may read: the fixed names plus the per-motor ESC names above.</summary>
        public static readonly string[] All = Join(
            new[] { ComPort, Mav, Cs, LastValidPacket, BaseStream, IsOpen, Armed, VehicleType, FrameText, HostMapMenu }, Current, Temp, Volt);

        private static string[] Join(params string[][] parts)
        {
            int n = 0;
            foreach (var p in parts) n += p.Length;
            var all = new string[n];
            n = 0;
            foreach (var p in parts) { p.CopyTo(all, n); n += p.Length; }
            return all;
        }

        public static bool Allowed(string member)
        {
            return Array.IndexOf(All, member) >= 0;
        }
    }

    /// <summary>Builds read-only accessors. Tolerates missing members, fields vs properties and hidden members.</summary>
    internal static class Getters
    {
        private const BindingFlags Inst = BindingFlags.Public | BindingFlags.Instance;
        private const BindingFlags Stat = BindingFlags.Public | BindingFlags.Static;

        /// <summary>Finds a readable public member (property with public getter, no index, or field).</summary>
        public static MemberInfo Find(Type type, string name, bool isStatic)
        {
            if (type == null || !MpNames.Allowed(name)) return null;
            var flags = isStatic ? Stat : Inst;
            for (var t = type; t != null; t = t.BaseType)
            {
                foreach (var p in t.GetProperties(flags | BindingFlags.DeclaredOnly))
                {
                    if (p.Name != name || p.GetIndexParameters().Length != 0) continue;
                    var g = p.GetGetMethod(false);
                    if (g != null) return p;
                }
                foreach (var f in t.GetFields(flags | BindingFlags.DeclaredOnly))
                    if (f.Name == name) return f;
            }
            return null;
        }

        private static Type TypeOf(MemberInfo m)
        {
            var p = m as PropertyInfo;
            return p != null ? p.PropertyType : ((FieldInfo)m).FieldType;
        }

        private static Expression Access(Expression instance, MemberInfo m)
        {
            var p = m as PropertyInfo;
            return p != null ? (Expression)Expression.Property(instance, p) : Expression.Field(instance, (FieldInfo)m);
        }

        /// <summary>
        /// Compiles "instance => (result)instance.member" (the static member when isStatic) for a member that passes
        /// the allowlist and whose type is accepted. Null when the member is missing or has the wrong type.
        /// </summary>
        private static TDelegate Compile<TDelegate>(Type type, string name, bool isStatic, Func<Type, bool> accepts, Type result)
            where TDelegate : class
        {
            var m = Find(type, name, isStatic);
            if (m == null || !accepts(TypeOf(m))) return null;
            ParameterExpression o = isStatic ? null : Expression.Parameter(typeof(object), "o");
            Expression body = Access(isStatic ? null : Expression.Convert(o, type), m);
            if (body.Type != result) body = Expression.Convert(body, result);
            return isStatic ? Expression.Lambda<TDelegate>(body).Compile() : Expression.Lambda<TDelegate>(body, o).Compile();
        }

        private static bool IsReference(Type t) { return !t.IsValueType; }

        private static bool IsNumber(Type t)
        {
            return t == typeof(float) || t == typeof(double) || t == typeof(int) || t == typeof(short)
                || t == typeof(ushort) || t == typeof(uint) || t == typeof(byte) || t == typeof(long);
        }

        public static Func<object> StaticObject(Type type, string name)
        {
            return Compile<Func<object>>(type, name, true, IsReference, typeof(object));
        }

        public static Func<object, object> Object(Type type, string name)
        {
            return Compile<Func<object, object>>(type, name, false, IsReference, typeof(object));
        }

        public static Func<object, float> Number(Type type, string name)
        {
            return Compile<Func<object, float>>(type, name, false, IsNumber, typeof(float));
        }

        /// <summary>Whole number or enum value.</summary>
        public static Func<object, int> Int(Type type, string name)
        {
            return Compile<Func<object, int>>(type, name, false, t => t.IsEnum || IsNumber(t), typeof(int));
        }

        public static Func<object, bool> Bool(Type type, string name)
        {
            return Compile<Func<object, bool>>(type, name, false, t => t == typeof(bool), typeof(bool));
        }

        public static Func<object, DateTime> Time(Type type, string name)
        {
            return Compile<Func<object, DateTime>>(type, name, false, t => t == typeof(DateTime), typeof(DateTime));
        }
    }

    /// <summary>
    /// Reads Mission Planner telemetry into the engine. Never throws; a broken chain reads as "no link".
    /// Accessors are rebuilt only when a runtime type changes; failed lookups retry at most every 5 s.
    /// </summary>
    internal sealed class MpReader
    {
        private const double RetryS = 5.0;
        private readonly FaultGuard _guard;

        private Func<object> _comPort;
        private bool _mainResolved;
        private double _nextMainTry;

        private Type _comType;
        private Func<object, object> _mav;
        private Func<object, DateTime> _comPacket;
        private Func<object, object> _baseStream;
        private Type _streamType;
        private Func<object, bool> _isOpen;

        private Type _mavType;
        private Func<object, object> _cs;
        private Func<object, DateTime> _mavPacket;
        private Func<object, int> _vehicleType;
        private Func<object, object> _frameText;

        private Type _csType;
        private Func<object, bool> _armed;
        private readonly Func<object, float>[] _curr = new Func<object, float>[MotorEngine.MaxMotors];
        private readonly Func<object, float>[] _temp = new Func<object, float>[MotorEngine.MaxMotors];
        private readonly Func<object, float>[] _volt = new Func<object, float>[MotorEngine.MaxMotors];
        private bool _warnedNoEsc;

        public MpReader(FaultGuard guard)
        {
            _guard = guard;
        }

        public bool HasMissionPlanner { get { return _mainResolved; } }

        /// <summary>Reads one sample. now = monotonic seconds (for retry pacing only).</summary>
        public void Read(MotorEngine engine, double now)
        {
            try
            {
                ReadCore(engine, now);
                _guard.Ok(Sites.Reader);   // consecutive-fault count restarts after every good read
            }
            catch (Exception ex)
            {
                // A getter threw (e.g. object disposed mid-reconnect). Report and show "no link" for this sample.
                _guard.Report(Sites.Reader, "read", ex);
                engine.SetLink(false, double.NaN);
            }
        }

        private void ReadCore(MotorEngine engine, double now)
        {
            if (!_mainResolved)
            {
                // Clock moved back (or garbage): never let a stale retry time block reading.
                if (double.IsNaN(now) || now < _nextMainTry - 2 * RetryS) _nextMainTry = now;
                if (now < _nextMainTry) { engine.SetLink(false, double.NaN); return; }
                _nextMainTry = now + RetryS;
                ResolveMain();
                if (!_mainResolved) { engine.SetLink(false, double.NaN); return; }
            }

            object com = _comPort();
            if (com == null) { engine.SetLink(false, double.NaN); return; }
            if (com.GetType() != _comType) ResolveCom(com.GetType());

            bool open = true;
            if (_baseStream != null)
            {
                object stream = _baseStream(com);
                if (stream == null) open = false;
                else
                {
                    if (stream.GetType() != _streamType)
                    {
                        _streamType = stream.GetType();
                        _isOpen = Getters.Bool(_streamType, MpNames.IsOpen);
                    }
                    if (_isOpen != null) open = _isOpen(stream);
                }
            }

            object mav = _mav != null ? _mav(com) : null;
            if (mav == null) { engine.SetLink(false, double.NaN); return; }
            if (mav.GetType() != _mavType) ResolveMav(mav.GetType());
            if (_vehicleType != null) engine.SetVehicle(_vehicleType(mav), _frameText != null ? _frameText(mav) as string : null);

            object cs = _cs != null ? _cs(mav) : null;
            if (cs == null) { engine.SetLink(false, double.NaN); return; }
            if (cs.GetType() != _csType) ResolveCs(cs.GetType());

            double age = double.NaN;
            var packetGetter = _mavPacket ?? _comPacket;
            if (packetGetter != null)
            {
                object src = _mavPacket != null ? mav : com;
                // Mission Planner stamps packets with DateTime.UtcNow: compare in the stamp's own time kind.
                age = MotorEngine.PacketAgeSeconds(packetGetter(src), DateTime.UtcNow, DateTime.Now);
            }
            engine.SetLink(open, age);

            if (_armed != null) engine.SetArmed(true, _armed(cs));
            else engine.SetArmed(false, false);

            for (int i = 0; i < MotorEngine.MaxMotors; i++)
            {
                float c = _curr[i] != null ? _curr[i](cs) : float.NaN;
                float t = _temp[i] != null ? _temp[i](cs) : float.NaN;
                float v = _volt[i] != null ? _volt[i](cs) : float.NaN;
                engine.SetMotor(i, c, t, v);
            }
        }

        private void ResolveMain()
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                string n;
                try { n = asm.GetName().Name; } catch { continue; }
                if (n != MpNames.Assembly) continue;
                var t = asm.GetType(MpNames.MainV2, false);
                if (t == null) continue;
                _comPort = Getters.StaticObject(t, MpNames.ComPort);
                if (_comPort != null)
                {
                    _mainResolved = true;
                    _guard.Info("Mission Planner found: " + asm.GetName().Version);
                    return;
                }
            }
        }

        private void ResolveCom(Type t)
        {
            _comType = t;
            _mav = Getters.Object(t, MpNames.Mav);
            _comPacket = Getters.Time(t, MpNames.LastValidPacket);
            _baseStream = Getters.Object(t, MpNames.BaseStream);
            _streamType = null; _isOpen = null;
            _mavType = null; _csType = null;
            if (_mav == null) _guard.Info("comPort has no readable MAV; showing no link");
        }

        private void ResolveMav(Type t)
        {
            _mavType = t;
            _cs = Getters.Object(t, MpNames.Cs);
            _mavPacket = Getters.Time(t, MpNames.LastValidPacket);
            _vehicleType = Getters.Int(t, MpNames.VehicleType);
            _frameText = Getters.Object(t, MpNames.FrameText);
            _csType = null;
            if (_cs == null) _guard.Info("MAV has no readable cs; showing no link");
        }

        private void ResolveCs(Type t)
        {
            _csType = t;
            _armed = Getters.Bool(t, MpNames.Armed);
            int found = 0;
            for (int i = 0; i < MotorEngine.MaxMotors; i++)
            {
                _curr[i] = Getters.Number(t, MpNames.Current[i]);
                _temp[i] = Getters.Number(t, MpNames.Temp[i]);
                _volt[i] = Getters.Number(t, MpNames.Volt[i]);
                if (_curr[i] != null) found++;
                if (_temp[i] != null) found++;
            }
            if (found < 2 * MotorEngine.MaxMotors && !_warnedNoEsc)
            {
                _warnedNoEsc = true;
                _guard.Info("ESC members found: " + found + " of " + 2 * MotorEngine.MaxMotors + " in this Mission Planner build");
            }
        }
    }

    /// <summary>Fault counter sites.</summary>
    internal static class Sites
    {
        public const int Init = 0, Loaded = 1, Exit = 2, MenuClick = 3, Tick = 4, Paint = 5,
            Mouse = 6, Menu = 7, Reader = 8, Window = 9, Settings = 10;
    }
}
