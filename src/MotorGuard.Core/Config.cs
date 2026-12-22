using System;
using System.Collections.Generic;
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

        /// <summary>Name of the active copter profile. Its values are Frame, OverloadA, ThrustLossA and OverheatC above.</summary>
        public string Profile = CopterProfile.DefaultName;
        private CopterProfile[] _others = new CopterProfile[0];   // the profiles not in use; replaced as a whole, so clones stay as they are

        public static readonly int[] AllowedScales = { 75, 100, 125, 150, 200 };
        public static readonly int[] AllowedBgOpacity = { 100, 80, 60, 40, 20 };

        /// <summary>Interface drawn on a see-through key colour (background faded or absent).</summary>
        public bool SeeThrough { get { return Transparent || BgOpacity < 100; } }

        public Config Clone()
        {
            return (Config)MemberwiseClone();
        }

        // ---------- copter profiles ----------
        public CopterProfile Active { get { return new CopterProfile(Profile, Frame, OverloadA, ThrustLossA, OverheatC); } }

        /// <summary>All profiles with the active one, sorted by name.</summary>
        public CopterProfile[] Profiles()
        {
            var all = new List<CopterProfile>(_others) { Active };
            all.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name));
            return all.ToArray();
        }

        /// <summary>Makes another profile the active one. False when there is no such profile or it is active already.</summary>
        public bool SwitchTo(string name)
        {
            int i = Array.FindIndex(_others, p => CopterProfile.SameName(p.Name, name));
            if (i < 0) return false;
            var next = _others[i];
            var others = (CopterProfile[])_others.Clone();
            others[i] = Active;
            _others = others;
            Use(next);
            return true;
        }

        /// <summary>asNew: adds the profile and makes it active. Otherwise it replaces the active one. Returns null, or what is wrong (then nothing changes).</summary>
        public string SaveProfile(CopterProfile p, bool asNew)
        {
            if (Array.Exists(_others, o => CopterProfile.SameName(o.Name, p.Name)) || (asNew && CopterProfile.SameName(Profile, p.Name))) return "This name is already used";
            if (asNew)
            {
                if (_others.Length + 1 >= CopterProfile.MaxCount) return CopterProfile.MaxCount + " copters at most";
                _others = new List<CopterProfile>(_others) { Active }.ToArray();
            }
            Use(p);
            return null;
        }

        /// <summary>Deletes the active profile and switches to the first one left. False for the last profile.</summary>
        public bool DeleteActive()
        {
            if (_others.Length == 0) return false;
            string gone = Profile;
            SwitchTo(Array.Find(Profiles(), p => !CopterProfile.SameName(p.Name, gone)).Name);
            _others = Array.FindAll(_others, p => !CopterProfile.SameName(p.Name, gone));
            return true;
        }

        private void Use(CopterProfile p)
        {
            Profile = p.Name; Frame = p.Frame; OverloadA = p.OverloadA; ThrustLossA = p.ThrustLossA; OverheatC = p.OverheatC;
        }

        /// <summary>Clamps every value into a safe range and fixes inconsistent combinations.</summary>
        public void Normalize()
        {
            if (Design != DesignKind.Rings && Design != DesignKind.Tapes) Design = DesignKind.Rings;
            if (Frame < FrameKind.Auto || Frame > FrameKind.X8) Frame = FrameKind.Auto;
            if (Theme == null || !IsThemeName(Theme)) Theme = "";
            if (Array.IndexOf(AllowedScales, ScalePercent) < 0) ScalePercent = 100;
            if (Array.IndexOf(AllowedBgOpacity, BgOpacity) < 0) BgOpacity = 100;
            if (!CopterProfile.IsName(Profile)) Profile = CopterProfile.DefaultName;
            OverloadA = Clamp(OverloadA, CopterProfile.OverloadMin, CopterProfile.OverloadMax, 100);
            ThrustLossA = Clamp(ThrustLossA, CopterProfile.ThrustLossMin, CopterProfile.ThrustLossMax, 120);
            if (ThrustLossA <= OverloadA) ThrustLossA = OverloadA + 1;
            OverheatC = Clamp(OverheatC, CopterProfile.OverheatMin, CopterProfile.OverheatMax, 100);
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
            return v < lo ? lo : v > hi ? hi : Math.Round(v, 3);   // the precision of the settings file
        }

        public string Serialize()
        {
            var ci = CultureInfo.InvariantCulture;
            var sb = new StringBuilder(512);
            sb.Append("# MotorGuard settings. Edit only while Mission Planner is closed.\r\n");
            sb.Append("design=").Append(Design == DesignKind.Tapes ? "tapes" : "rings").Append("\r\n");
            sb.Append("profile=").Append(Profile).Append("\r\n");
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
            sb.Append("overload_a=").Append(CopterProfile.Text(OverloadA)).Append("\r\n");
            sb.Append("thrust_loss_a=").Append(CopterProfile.Text(ThrustLossA)).Append("\r\n");
            sb.Append("overheat_c=").Append(CopterProfile.Text(OverheatC)).Append("\r\n");
            sb.Append("lost_after_s=").Append(CopterProfile.Text(LostAfterS)).Append("\r\n");
            foreach (var p in _others) sb.Append("saved_profile=").Append(p.Line).Append("\r\n");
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
            var others = new List<CopterProfile>();
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#' || line[0] == ';') continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) { badLines++; continue; }
                var key = line.Substring(0, eq).Trim().ToLowerInvariant();
                var val = line.Substring(eq + 1).Split('#')[0].Trim();
                double d; int i; bool b;
                bool okD = CopterProfile.TryNumber(val, out d);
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
                    case "profile": if (CopterProfile.IsName(val)) c.Profile = val; else ok = false; break;
                    case "saved_profile": var p = CopterProfile.FromLine(val); if (p != null) others.Add(p); else ok = false; break;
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
                if (!ok) Reject(key, ref badLines, ref rejected);
            }
            // only now is the active name known: one profile per name, and not more than fit in the menu
            var kept = new List<CopterProfile>();
            foreach (var p in others)
            {
                if (kept.Count + 1 < CopterProfile.MaxCount && !CopterProfile.SameName(p.Name, c.Profile) && !kept.Exists(k => CopterProfile.SameName(k.Name, p.Name))) kept.Add(p);
                else Reject("saved_profile", ref badLines, ref rejected);
            }
            c._others = kept.ToArray();
            if (c.WindowX == NoPosition || c.WindowY == NoPosition) { c.WindowX = NoPosition; c.WindowY = NoPosition; }
            c.Normalize();
            return c;
        }

        private static void Reject(string key, ref int badLines, ref string rejected)
        {
            badLines++;
            if (Array.IndexOf(rejected.Split(' '), key) < 0) rejected = (rejected + " " + key).TrimStart();
        }
    }
}
