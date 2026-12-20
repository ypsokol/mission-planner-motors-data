using System;

namespace MotorGuard.Core
{
    public enum LinkState { NoLink = 0, Live = 1, Lost = 2 }

    /// <summary>What the single message strip shows. Red kinds first, then grey status kinds.</summary>
    public enum MessageKind { None = 0, ThrustLoss = 1, Overheat = 2, Overload = 3, NoLink = 4, NoEscData = 5 }

    public enum AlarmKind { Overload = 0, ThrustLoss = 1, Overheat = 2 }

    /// <summary>
    /// All motor logic for four motors (ArduPilot Quad X numbering M1..M4).
    /// Feed raw inputs with SetLink/SetArmed/SetMotor, then call Update.
    /// No debounce, no smoothing, no timers: every alarm follows the latest sample directly.
    /// No allocations after construction; never throws on any numeric input.
    /// </summary>
    public sealed class MotorEngine
    {
        public const int MotorCount = 4;
        public const float CurrentMin = -5f, CurrentMax = 1000f;
        public const float TempMin = -60f, TempMax = 250f;

        private Config _cfg;
        private readonly float[] _curr = new float[MotorCount];
        private readonly float[] _temp = new float[MotorCount];
        private readonly float[] _peak = new float[MotorCount];
        private readonly bool[] _alarm = new bool[MotorCount * 3];
        private bool _inConnected;
        private double _inPacketAge = double.NaN;
        private bool _inArmedKnown, _inArmed, _prevArmed;

        public MotorEngine(Config cfg)
        {
            SetConfig(cfg);
            for (int i = 0; i < MotorCount; i++) { _curr[i] = float.NaN; _temp[i] = float.NaN; _peak[i] = float.NaN; }
            Link = LinkState.NoLink;
            Message = MessageKind.NoLink;
        }

        public void SetConfig(Config cfg)
        {
            var c = (cfg ?? new Config()).Clone();
            c.Normalize();
            _cfg = c;
        }

        // ---------- inputs ----------
        public void SetLink(bool connected, double packetAgeSeconds)
        {
            _inConnected = connected;
            _inPacketAge = packetAgeSeconds;
        }

        public void SetArmed(bool known, bool armed) { _inArmedKnown = known; _inArmed = armed; }

        /// <summary>Stores the latest sample. Invalid numbers are kept as "unknown".
        /// Voltage is used only to tell "ESC telemetry present" (idle current is 0, some ESCs report no temperature).</summary>
        public void SetMotor(int index, float current, float temperature, float voltage = float.NaN)
        {
            if ((uint)index >= MotorCount) return;
            _pendingCurr[index] = SanitizeCurrent(current);
            _pendingTemp[index] = SanitizeTemp(temperature);
            _pendingVolt[index] = float.IsNaN(voltage) || float.IsInfinity(voltage) || voltage <= 0f || voltage > 200f ? float.NaN : voltage;
        }

        private readonly float[] _pendingCurr = { float.NaN, float.NaN, float.NaN, float.NaN };
        private readonly float[] _pendingTemp = { float.NaN, float.NaN, float.NaN, float.NaN };
        private readonly float[] _pendingVolt = { float.NaN, float.NaN, float.NaN, float.NaN };

        /// <summary>
        /// Age of the last packet. Mission Planner stores it as DateTime.UtcNow (Kind = Utc); older builds or forks may
        /// use local time. The stamp's own Kind decides; for Unspecified the reading closer to now wins.
        /// Never received (MinValue) = +Infinity. A stamp far in the future (PC clock changed) = NaN (unknown).
        /// </summary>
        public static double PacketAgeSeconds(DateTime last, DateTime utcNow, DateTime localNow)
        {
            if (last.Year < 2000) return double.PositiveInfinity;
            double u = (utcNow - last).TotalSeconds, l = (localNow - last).TotalSeconds;
            double age = last.Kind == DateTimeKind.Utc ? u
                : last.Kind == DateTimeKind.Local ? l
                : Math.Abs(u) <= Math.Abs(l) ? u : l;
            return age < -60 ? double.NaN : age;
        }

        public static float SanitizeCurrent(float v)
        {
            if (float.IsNaN(v) || float.IsInfinity(v) || v < CurrentMin || v > CurrentMax) return float.NaN;
            return v < 0 ? 0 : v;
        }

        public static float SanitizeTemp(float v)
        {
            if (float.IsNaN(v) || float.IsInfinity(v) || v < TempMin || v > TempMax) return float.NaN;
            return v;
        }

        // ---------- outputs ----------
        public LinkState Link { get; private set; }
        public MessageKind Message { get; private set; }
        public float Current(int i) { return (uint)i < MotorCount ? _curr[i] : float.NaN; }
        public float Temp(int i) { return (uint)i < MotorCount ? _temp[i] : float.NaN; }
        public float Peak(int i) { return (uint)i < MotorCount ? _peak[i] : float.NaN; }
        public bool AlarmActive(int motor, AlarmKind kind)
        {
            return (uint)motor < MotorCount && _alarm[motor * 3 + (int)kind];
        }
        public bool MotorAlarm(int i)
        {
            if ((uint)i >= MotorCount) return false;
            int b = i * 3;
            return _alarm[b] || _alarm[b + 1] || _alarm[b + 2];
        }
        public int AlarmMask
        {
            get
            {
                int m = 0;
                for (int i = 0; i < MotorCount; i++) if (MotorAlarm(i)) m |= 1 << i;
                return m;
            }
        }
        public Config Settings { get { return _cfg; } }

        // ---------- update ----------
        public void Update()
        {
            double age = _inPacketAge;
            LinkState link;
            if (!_inConnected) link = LinkState.NoLink;
            else if (double.IsNaN(age) || age < 0) link = LinkState.Live;   // age unknown: trust the open connection
            else if (age < _cfg.LostAfterS) link = LinkState.Live;           // +Infinity falls through to Lost
            else link = LinkState.Lost;
            Link = link;

            if (link != LinkState.Live)
            {
                // Keep the last values (UI greys them); no alarms without fresh data.
                Array.Clear(_alarm, 0, _alarm.Length);
                Message = MessageKind.NoLink;
                return;
            }

            if (_inArmedKnown)
            {
                if (_inArmed && !_prevArmed) for (int i = 0; i < MotorCount; i++) _peak[i] = float.NaN; // new flight
                _prevArmed = _inArmed;
            }

            bool loss = false, heat = false, over = false, anyEsc = false;
            for (int i = 0; i < MotorCount; i++)
            {
                float c = _pendingCurr[i], t = _pendingTemp[i];
                _curr[i] = c; _temp[i] = t;
                if ((!float.IsNaN(c) && c != 0f) || (!float.IsNaN(t) && t != 0f) || !float.IsNaN(_pendingVolt[i])) anyEsc = true;
                if (!float.IsNaN(c) && (float.IsNaN(_peak[i]) || c > _peak[i])) _peak[i] = c;

                int b = i * 3;
                bool o = !float.IsNaN(c) && c > _cfg.OverloadA;
                bool l = !float.IsNaN(c) && c > _cfg.ThrustLossA;
                bool h = !float.IsNaN(t) && t > _cfg.OverheatC;
                _alarm[b + (int)AlarmKind.Overload] = o;
                _alarm[b + (int)AlarmKind.ThrustLoss] = l;
                _alarm[b + (int)AlarmKind.Overheat] = h;
                loss |= l; heat |= h; over |= o;
            }

            if (loss) Message = MessageKind.ThrustLoss;
            else if (heat) Message = MessageKind.Overheat;
            else if (over) Message = MessageKind.Overload;
            else if (!anyEsc) Message = MessageKind.NoEscData;
            else Message = MessageKind.None;
        }

        public static bool IsRed(MessageKind k)
        {
            return k == MessageKind.ThrustLoss || k == MessageKind.Overheat || k == MessageKind.Overload;
        }

        /// <summary>Strip text. Alarm notifications are Russian (pilot's request); status text is English.</summary>
        public static string MessageText(MessageKind k)
        {
            switch (k)
            {
                case MessageKind.ThrustLoss: return "Потеря тяги";
                case MessageKind.Overheat: return "Перегрев";
                case MessageKind.Overload: return "Перегрузка";
                case MessageKind.NoLink: return "No link";
                case MessageKind.NoEscData: return "No ESC data";
                default: return string.Empty;
            }
        }
    }
}
