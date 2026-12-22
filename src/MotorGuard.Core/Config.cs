using System;
using System.Globalization;
using System.Text;

namespace MotorGuard.Core
{
    public enum DesignKind { Rings = 0, Tapes = 1 }

    /// <summary>
    /// All user settings and alarm thresholds. Plain data; parsing never throws and always
    /// produces a valid, clamped configuration.
    /// </summary>
    public sealed class Config
    {
        public const int NoPosition = int.MinValue;

        public DesignKind Design = DesignKind.Rings;
        public FrameKind Frame = FrameKind.Auto; // which motors the vehicle has; Auto = from the vehicle type
        public bool Pinned = true;
        public bool Visible;                    // window was open when Mission Planner last closed
        public int BgOpacity = 100;             // background plate only: 100 (solid), 80, 60, 40, 20
        public bool Transparent;                // transparent design: no background plate at all
        public string Theme = "";               // colour theme name; empty or unknown = the default theme
        public bool Rounded = true;             // rounded window corners
        public int ScalePercent = 100;          // 75, 100, 125, 150, 200
        public int WindowX = NoPosition;        // screen position in pixels, NoPosition = default
        public int WindowY = NoPosition;

        public double OverloadA = 100;          // Перегрузка: load above this
        public double ThrustLossA = 120;        // Потеря тяги: load above this
        public double OverheatC = 100;          // Перегрев: temperature above this
        public double LostAfterS = 5;           // packet age that counts as "No link"

        public static readonly int[] AllowedScales = { 75, 100, 125, 150, 200 };
        public static readonly int[] AllowedBgOpacity = { 100, 80, 60, 40, 20 };

        /// <summary>Interface drawn on a see-through key colour (background faded or absent).</summary>
        public bool SeeThrough { get { return Transparent || BgOpacity < 100; } }

        public Config Clone()
        {
            return (Config)MemberwiseClone();
        }

        /// <summary>Clamps every value into a safe range and fixes inconsistent combinations.</summary>
        public void Normalize()
        {
            if (Design != DesignKind.Rings && Design != DesignKind.Tapes) Design = DesignKind.Rings;
            if (Frame < FrameKind.Auto || Frame > FrameKind.X8) Frame = FrameKind.Auto;
            if (Theme == null || !IsThemeName(Theme)) Theme = "";
            if (Array.IndexOf(AllowedScales, ScalePercent) < 0) ScalePercent = 100;
            if (Array.IndexOf(AllowedBgOpacity, BgOpacity) < 0) BgOpacity = 100;
            OverloadA = Clamp(OverloadA, 5, 500, 100);
            ThrustLossA = Clamp(ThrustLossA, 5, 600, 120);
            if (ThrustLossA <= OverloadA) ThrustLossA = OverloadA + 1;
            OverheatC = Clamp(OverheatC, 20, 200, 100);
            LostAfterS = Clamp(LostAfterS, 1, 120, 5);
            if (WindowX != NoPosition && (WindowX < -100000 || WindowX > 100000)) WindowX = NoPosition;
            if (WindowY != NoPosition && (WindowY < -100000 || WindowY > 100000)) WindowY = NoPosition;
        }

        /// <summary>A theme name is up to 32 letters and spaces (the plugin maps it to a theme; Core knows no themes).</summary>
        private static bool IsThemeName(string v)
        {
            if (v.Length > 32) return false;
            foreach (char ch in v) if (!char.IsLetter(ch) && ch != ' ') return false;
            return true;
        }

        /// <summary>Flag value: an integer (0 = off, anything else on), "true" or "false".</summary>
        private static bool TryBool(string val, out bool b)
        {
            int i;
            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out i)) { b = i != 0; return true; }
            if (val.Equals("true", StringComparison.OrdinalIgnoreCase)) { b = true; return true; }
            if (val.Equals("false", StringComparison.OrdinalIgnoreCase)) { b = false; return true; }
            b = false;
            return false;
        }

        private static double Clamp(double v, double lo, double hi, double fallback)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return fallback;
            return v < lo ? lo : v > hi ? hi : v;
        }

        public string Serialize()
        {
            var ci = CultureInfo.InvariantCulture;
            var sb = new StringBuilder(512);
            sb.Append("# MotorGuard settings. Edit only while Mission Planner is closed.\r\n");
            sb.Append("design=").Append(Design == DesignKind.Tapes ? "tapes" : "rings").Append("\r\n");
            sb.Append("frame=").Append(Frames.Keys[(int)Frame]).Append("\r\n");
            sb.Append("pinned=").Append(Pinned ? "1" : "0").Append("\r\n");
            sb.Append("visible=").Append(Visible ? "1" : "0").Append("\r\n");
            sb.Append("bg_opacity=").Append(BgOpacity.ToString(ci)).Append("\r\n");
            sb.Append("transparent=").Append(Transparent ? "1" : "0").Append("\r\n");
            if (Theme.Length > 0) sb.Append("theme=").Append(Theme).Append("\r\n");
            sb.Append("rounded=").Append(Rounded ? "1" : "0").Append("\r\n");
            sb.Append("scale=").Append(ScalePercent.ToString(ci)).Append("\r\n");
            if (WindowX != NoPosition && WindowY != NoPosition)
            {
                sb.Append("x=").Append(WindowX.ToString(ci)).Append("\r\n");
                sb.Append("y=").Append(WindowY.ToString(ci)).Append("\r\n");
            }
            sb.Append("overload_a=").Append(OverloadA.ToString("0.###", ci)).Append("\r\n");
            sb.Append("thrust_loss_a=").Append(ThrustLossA.ToString("0.###", ci)).Append("\r\n");
            sb.Append("overheat_c=").Append(OverheatC.ToString("0.###", ci)).Append("\r\n");
            sb.Append("lost_after_s=").Append(LostAfterS.ToString("0.###", ci)).Append("\r\n");
            return sb.ToString();
        }

        public static Config Parse(string text, out int badLines)
        {
            return Parse(text, out badLines, out _);
        }

        /// <summary>
        /// Parses settings text. Unknown keys and bad values are ignored; never throws. Files are edited by hand:
        /// "80,5" and a "# comment" after the value are accepted. rejected = names of the settings with a bad value.
        /// </summary>
        public static Config Parse(string text, out int badLines, out string rejected)
        {
            var c = new Config();
            badLines = 0;
            rejected = "";
            if (string.IsNullOrEmpty(text)) { c.Normalize(); return c; }
            if (text.Length > 64 * 1024) text = text.Substring(0, 64 * 1024);
            var ci = CultureInfo.InvariantCulture;
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#' || line[0] == ';') continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) { badLines++; continue; }
                var key = line.Substring(0, eq).Trim().ToLowerInvariant();
                var val = line.Substring(eq + 1).Split('#')[0].Trim();
                double d; int i; bool b;
                bool okD = double.TryParse(val.Replace(',', '.'), NumberStyles.Float, ci, out d);
                bool okI = int.TryParse(val, NumberStyles.Integer, ci, out i);
                bool okB = TryBool(val, out b);
                bool ok = true;
                switch (key)
                {
                    case "design":
                        if (val.Equals("tapes", StringComparison.OrdinalIgnoreCase)) c.Design = DesignKind.Tapes;
                        else if (val.Equals("rings", StringComparison.OrdinalIgnoreCase)) c.Design = DesignKind.Rings;
                        else ok = false;
                        break;
                    case "frame":
                        int f = Array.IndexOf(Frames.Keys, val.ToLowerInvariant());
                        if (f >= 0) c.Frame = (FrameKind)f; else ok = false;
                        break;
                    case "pinned": if (okB) c.Pinned = b; else ok = false; break;
                    case "visible": if (okB) c.Visible = b; else ok = false; break;
                    case "theme": if (IsThemeName(val)) c.Theme = val; else ok = false; break;
                    case "rounded": if (okB) c.Rounded = b; else ok = false; break;
                    case "scale": if (okI) c.ScalePercent = i; else ok = false; break;
                    case "bg_opacity": if (okI) c.BgOpacity = i; else ok = false; break;
                    case "transparent": if (okB) c.Transparent = b; else ok = false; break;
                    case "x": if (okI) c.WindowX = i; else ok = false; break;
                    case "y": if (okI) c.WindowY = i; else ok = false; break;
                    case "overload_a": if (okD) c.OverloadA = d; else ok = false; break;
                    case "thrust_loss_a": if (okD) c.ThrustLossA = d; else ok = false; break;
                    case "overheat_c": if (okD) c.OverheatC = d; else ok = false; break;
                    case "lost_after_s": if (okD) c.LostAfterS = d; else ok = false; break;
                    default: ok = true; break; // unknown key: ignore silently (forward compatible)
                }
                if (ok) continue;
                badLines++;
                if (Array.IndexOf(rejected.Split(' '), key) < 0) rejected = (rejected + " " + key).TrimStart();
            }
            if (c.WindowX == NoPosition || c.WindowY == NoPosition) { c.WindowX = NoPosition; c.WindowY = NoPosition; }
            c.Normalize();
            return c;
        }
    }
}
