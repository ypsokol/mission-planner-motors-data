using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace MotorGuard.Plugin
{
    /// <summary>Colour roles. Tone index = position in the tone pen/brush arrays.</summary>
    internal enum Tone { Ok = 0, Amber = 1, Red = 2, OkOnRed = 3, AmberOnRed = 4, RedOnRed = 5, Grey = 6 }

    /// <summary>
    /// Every pen, brush, font and string format the designs use, created once from a <see cref="Palette"/> (the theme).
    /// The painters only read from here, so painting never allocates, and this is the one place that owns (and
    /// disposes) the GDI objects. A theme change builds a new Paints and disposes the old one.
    /// </summary>
    internal sealed class Paints : IDisposable
    {
        public readonly Pen[] Outer = new Pen[7], Inner = new Pen[7];
        public readonly SolidBrush[] ToneBrush = new SolidBrush[7];
        public readonly SolidBrush IconBrush, CloseHot, HaloOk, HaloAmber, HaloRed, Bg, Surf, Surf2, Hover, T1, T2, T3, MsgRed, White, PinkText, PinkLabel, OnRedTrack, BoxOnRed, OkBrush, AmberZone, RedZone, OkZone;
        public readonly Pen Hair, HairArm, TrackOuter, TrackInner, TrackOuterRed, TrackInnerRed, BandAmber, BandRed,
            Limit, Peak, PeakOnRed, Rim, BoxHair, BoxAmber, Icon, IconPin, IconClose;
        public readonly Font Value, Value3, Temp, Label, Msg, MsgGrey, TapeValue, TapeTemp, Unit;
        public readonly StringFormat Center, Left, Right;
        public readonly SolidBrush Key, Plate, PlateHot;
        public readonly Pen PlateRim;
        public readonly Palette Theme;
        private bool _disposed;

        public Paints(Palette t)
        {
            Theme = t;
            var toneColors = new[] { t.Green, t.Yellow, t.Red, t.OkOnRed, t.AmberOnRed, t.RedOnRed, t.InactiveValue };
            for (int i = 0; i < 7; i++)
            {
                Outer[i] = new Pen(toneColors[i], 5f);
                Inner[i] = new Pen(toneColors[i], 2.5f);
                ToneBrush[i] = new SolidBrush(toneColors[i]);
            }
            Bg = new SolidBrush(t.Background); Surf = new SolidBrush(t.Slate); Surf2 = new SolidBrush(t.Track); Hover = new SolidBrush(t.ButtonHover);
            T1 = new SolidBrush(t.Value); T2 = new SolidBrush(t.FooterText); T3 = new SolidBrush(t.InactiveValue);
            MsgRed = new SolidBrush(t.GpsBad); White = new SolidBrush(Color.White);
            PinkText = new SolidBrush(t.AlarmText); PinkLabel = new SolidBrush(t.AlarmLabel);
            OnRedTrack = new SolidBrush(Color.FromArgb(90, 0, 0, 0));
            BoxOnRed = new SolidBrush(Color.FromArgb(72, 0, 0, 0));
            OkBrush = new SolidBrush(t.Green);
            OkZone = new SolidBrush(Color.FromArgb(140, t.Green));
            AmberZone = new SolidBrush(Color.FromArgb(204, t.Yellow));
            RedZone = new SolidBrush(Color.FromArgb(217, t.Red));

            Hair = new Pen(t.ChromeLine, 1f);
            HairArm = new Pen(t.ChromeLine, 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            TrackOuter = new Pen(t.Track, 5f); TrackInner = new Pen(t.Track, 2.5f);
            TrackOuterRed = new Pen(Color.FromArgb(90, 0, 0, 0), 5f); TrackInnerRed = new Pen(Color.FromArgb(90, 0, 0, 0), 2.5f);
            BandAmber = new Pen(Color.FromArgb(180, t.Yellow), 1f); BandRed = new Pen(Color.FromArgb(204, t.Red), 1f);
            Limit = new Pen(t.Value, 1.4f);
            Peak = new Pen(Color.FromArgb(140, t.Value), 1f); PeakOnRed = new Pen(Color.White, 1f);
            Rim = new Pen(t.AlarmRim, 1.2f);
            BoxHair = new Pen(t.ChromeLine, 1f); BoxAmber = new Pen(t.Yellow, 1f);
            Icon = new Pen(t.ButtonIcon, 1.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            IconPin = new Pen(t.Green, 1.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            IconClose = new Pen(t.Value, 1.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            IconBrush = new SolidBrush(t.ButtonIcon);
            CloseHot = new SolidBrush(Color.FromArgb(0xC4, 0x2B, 0x1C));   // red in every theme, never mistaken for the grey tiles
            HaloOk = new SolidBrush(Color.FromArgb(56, t.Green)); HaloAmber = new SolidBrush(Color.FromArgb(56, t.Yellow)); HaloRed = new SolidBrush(Color.FromArgb(56, t.Red));
            Key = new SolidBrush(Renderer.Key);
            Plate = new SolidBrush(t.ButtonBack);
            PlateHot = new SolidBrush(t.PlateHover);
            PlateRim = new Pen(t.Border, 1f);

            // Rings (design 2b): big current, three-digit values one size smaller so they stay inside the ring;
            // temperature in the open gap at the bottom of the ring. No motor labels (position on the frame identifies the motor).
            Value = MakeFont(28f, true); Value3 = MakeFont(23f, true); Temp = MakeFont(15f, true); Label = MakeFont(7f, true);
            Msg = MakeFont(14f, true); MsgGrey = MakeFont(14f, false);
            TapeValue = MakeFont(10.5f, true); TapeTemp = MakeFont(9.5f, true); Unit = MakeFont(6.5f, true);

            Center = MakeFormat(StringAlignment.Center);
            Left = MakeFormat(StringAlignment.Near);
            Right = MakeFormat(StringAlignment.Far);
        }

        private static StringFormat MakeFormat(StringAlignment a)
        {
            var f = new StringFormat(StringFormat.GenericTypographic) { Alignment = a, LineAlignment = StringAlignment.Center };
            f.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
            return f;
        }

        private static readonly string[] BoldFamilies = { "Segoe UI Semibold", "Inter SemiBold" };
        private static readonly string[] Families = { "Segoe UI", "Inter", "DejaVu Sans", "Arial" };

        private static Font MakeFont(float px, bool strong)
        {
            if (strong)
            {
                foreach (var name in BoldFamilies)
                {
                    var f = TryFont(name, px, FontStyle.Regular);
                    if (f != null) return f;
                }
            }
            foreach (var name in Families)
            {
                var f = TryFont(name, px, strong ? FontStyle.Bold : FontStyle.Regular);
                if (f != null) return f;
            }
            return new Font(FontFamily.GenericSansSerif, px, strong ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
        }

        private static Font TryFont(string family, float px, FontStyle style)
        {
            try
            {
                using (var ff = new FontFamily(family))
                {
                    if (!ff.IsStyleAvailable(style)) return null;
                    var f = new Font(ff, px, style, GraphicsUnit.Pixel);
                    return string.Equals(f.FontFamily.Name, family, StringComparison.OrdinalIgnoreCase) ? f : Dispose(f);
                }
            }
            catch (ArgumentException) { return null; }
        }

        private static Font Dispose(Font f) { f.Dispose(); return null; }

        internal bool IsDisposed { get { return _disposed; } }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            foreach (var p in Outer) p.Dispose();
            foreach (var p in Inner) p.Dispose();
            foreach (var b in ToneBrush) b.Dispose();
            foreach (var d in new IDisposable[] { Bg, Surf, Surf2, Hover, T1, T2, T3, MsgRed, White, PinkText, PinkLabel, OnRedTrack, BoxOnRed, OkBrush, AmberZone, RedZone, OkZone,
                Hair, HairArm, TrackOuter, TrackInner, TrackOuterRed, TrackInnerRed, BandAmber, BandRed, Limit, Peak, PeakOnRed, Rim, BoxHair, BoxAmber, Icon, IconPin,
                Value, Value3, Temp, Label, Msg, MsgGrey, TapeValue, TapeTemp, Unit, Center, Left, Right,
                Key, Plate, PlateHot, PlateRim, IconClose, IconBrush, CloseHot, HaloOk, HaloAmber, HaloRed })
                d.Dispose();
        }
    }
}
