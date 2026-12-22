using System;
using System.Globalization;

namespace MotorGuard.Core
{
    /// <summary>One copter: name, motors and alarm limits. Never changes after it was made, so threads may share it.</summary>
    public sealed class CopterProfile
    {
        public const string DefaultName = "Default";
        public const int MaxCount = 20, MaxName = 24;
        public const double OverloadMin = 5, OverloadMax = 500, ThrustLossMin = 5, ThrustLossMax = 600, OverheatMin = 20, OverheatMax = 200;

        public readonly string Name;
        public readonly FrameKind Frame;
        public readonly double OverloadA, ThrustLossA, OverheatC;

        internal CopterProfile(string name, FrameKind frame, double overloadA, double thrustLossA, double overheatC)
        {
            Name = name; Frame = frame; OverloadA = overloadA; ThrustLossA = thrustLossA; OverheatC = overheatC;
        }

        /// <summary>"60 / 72 A, 90 °C" for the menu.</summary>
        public string Limits { get { return Text(OverloadA) + " / " + Text(ThrustLossA) + " A, " + Text(OverheatC) + " °C"; } }

        /// <summary>Makes a profile from typed text. Returns null, or what is wrong (then profile is null): a value is never corrected silently.</summary>
        public static string Check(string name, FrameKind frame, string overload, string thrustLoss, string overheat, out CopterProfile profile)
        {
            profile = null;
            name = (name ?? "").Trim();
            if (!IsName(name)) return "Name: 1 to " + MaxName + " characters, without | and #";
            string over = MotorEngine.MessageText(MessageKind.Overload), loss = MotorEngine.MessageText(MessageKind.ThrustLoss);
            if (!TryLimit(overload, OverloadMin, OverloadMax, out double o)) return Range(over, OverloadMin, OverloadMax, " A");
            if (!TryLimit(thrustLoss, ThrustLossMin, ThrustLossMax, out double l)) return Range(loss, ThrustLossMin, ThrustLossMax, " A");
            if (l <= o) return loss + " must be higher than " + over;
            if (!TryLimit(overheat, OverheatMin, OverheatMax, out double h)) return Range(MotorEngine.MessageText(MessageKind.Overheat), OverheatMin, OverheatMax, " °C");
            profile = new CopterProfile(name, frame, o, l, h);
            return null;
        }

        /// <summary>Reads a "saved_profile" value (see Line); null when anything in it is wrong.</summary>
        internal static CopterProfile FromLine(string value)
        {
            var f = value.Split('|');
            if (f.Length != 5) return null;
            int frame = Array.IndexOf(Frames.Keys, f[1].Trim().ToLowerInvariant());
            if (frame < 0) return null;
            Check(f[0], (FrameKind)frame, f[2], f[3], f[4], out CopterProfile p);
            return p;
        }

        /// <summary>The "saved_profile" value: name|frame|overload|thrust loss|overheat.</summary>
        internal string Line { get { return string.Join("|", Name, Frames.Keys[(int)Frame], Text(OverloadA), Text(ThrustLossA), Text(OverheatC)); } }

        internal static bool IsName(string v)
        {
            if (string.IsNullOrEmpty(v) || v.Length > MaxName || v != v.Trim()) return false;
            foreach (char ch in v) if (ch == '|' || ch == '#' || char.IsControl(ch)) return false;
            return true;
        }

        internal static bool SameName(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        /// <summary>A number typed by hand: point or comma.</summary>
        internal static bool TryNumber(string text, out double value)
        {
            return double.TryParse((text ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        /// <summary>A number as it is written in the settings file.</summary>
        public static string Text(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

        private static bool TryLimit(string text, double min, double max, out double value)
        {
            if (!TryNumber(text, out value)) return false;
            value = Math.Round(value, 3);          // the precision of the settings file
            return value >= min && value <= max;   // false for NaN too
        }

        private static string Range(string name, double min, double max, string unit) { return name + ": " + Text(min) + " to " + Text(max) + unit; }
    }
}
