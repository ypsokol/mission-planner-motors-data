using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace MotorGuard.Plugin
{
    /// <summary>Colour roles. Tone index = position in the tone pen/brush arrays.</summary>
    internal enum Tone { Ok = 0, Amber = 1, Red = 2, OkOnRed = 3, AmberOnRed = 4, RedOnRed = 5, Grey = 6 }

    /// <summary>
    /// Every colour, pen, brush, font and string format the designs use, created once. The painters only read from
    /// here, so painting never allocates, and this is the one place that owns (and disposes) the GDI objects.
    /// </summary>
    internal sealed class Palette : IDisposable
    {
        private static readonly Color CBg = Hex(0x121418), CSurf = Hex(0x1A1D23), CSurf2 = Hex(0x20242B), CHair = Hex(0x2C313A);
        private static readonly Color CT1 = Hex(0xECEFF3), CT2 = Hex(0x8D96A3), CT3 = Hex(0x5A6270);
        private static readonly Color COk = Hex(0x3DBE84), CAmber = Hex(0xF5B53D), CRed = Hex(0xF0544C);
        private static readonly Color CMsgRed = Hex(0xC7313A), CRim = Hex(0xFF5A5F), CPinkText = Hex(0xFFD3CC), CPinkLabel = Hex(0xFFB3AA);
        private static readonly Color[] ToneColors =
        {
            COk, CAmber, CRed, Hex(0x5EE0A2), Hex(0xFFC64D), Hex(0xFFE1DC), CT3
        };

        public readonly Pen[] Outer = new Pen[7], Inner = new Pen[7];
        public readonly SolidBrush[] ToneBrush = new SolidBrush[7];
        public readonly SolidBrush Bg, Surf, Surf2, T1, T2, T3, MsgRed, White, PinkText, PinkLabel, OnRedTrack, BoxOnRed, OkBrush, AmberZone, RedZone, OkZone;
        public readonly Pen Hair, HairArm, TrackOuter, TrackInner, TrackOuterRed, TrackInnerRed, BandAmber, BandRed,
            Limit, Peak, PeakOnRed, Rim, BoxHair, BoxAmber, Icon, IconPin;
        public readonly Font Value, Value3, Temp, Label, Msg, MsgGrey, TapeValue, TapeTemp, Unit;
        public readonly StringFormat Center, Left, Right;
        public readonly SolidBrush Key, Plate, PlateHot;
        public readonly Pen PlateRim;
        private bool _disposed;

        public Palette()
        {
            for (int i = 0; i < 7; i++)
            {
                Outer[i] = new Pen(ToneColors[i], 5f);
                Inner[i] = new Pen(ToneColors[i], 2.5f);
                ToneBrush[i] = new SolidBrush(ToneColors[i]);
            }
            Bg = new SolidBrush(CBg); Surf = new SolidBrush(CSurf); Surf2 = new SolidBrush(CSurf2);
            T1 = new SolidBrush(CT1); T2 = new SolidBrush(CT2); T3 = new SolidBrush(CT3);
            MsgRed = new SolidBrush(CMsgRed); White = new SolidBrush(Color.White);
            PinkText = new SolidBrush(CPinkText); PinkLabel = new SolidBrush(CPinkLabel);
            OnRedTrack = new SolidBrush(Color.FromArgb(90, 0, 0, 0));
            BoxOnRed = new SolidBrush(Color.FromArgb(72, 0, 0, 0));
            OkBrush = new SolidBrush(COk);
            OkZone = new SolidBrush(Color.FromArgb(140, COk));
            AmberZone = new SolidBrush(Color.FromArgb(204, CAmber));
            RedZone = new SolidBrush(Color.FromArgb(217, CRed));

            Hair = new Pen(CHair, 1f);
            HairArm = new Pen(CHair, 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            TrackOuter = new Pen(CSurf2, 5f); TrackInner = new Pen(CSurf2, 2.5f);
            TrackOuterRed = new Pen(Color.FromArgb(90, 0, 0, 0), 5f); TrackInnerRed = new Pen(Color.FromArgb(90, 0, 0, 0), 2.5f);
            BandAmber = new Pen(Color.FromArgb(180, CAmber), 1f); BandRed = new Pen(Color.FromArgb(204, CRed), 1f);
            Limit = new Pen(CT1, 1.4f);
            Peak = new Pen(Color.FromArgb(140, CT1), 1f); PeakOnRed = new Pen(Color.White, 1f);
            Rim = new Pen(CRim, 1.2f);
            BoxHair = new Pen(CHair, 1f); BoxAmber = new Pen(CAmber, 1f);
            Icon = new Pen(CT2, 1.3f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            IconPin = new Pen(COk, 1.3f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            Key = new SolidBrush(Renderer.Key);
            Plate = new SolidBrush(Hex(0x1E2229));
            PlateHot = new SolidBrush(Hex(0x2C323C));
            PlateRim = new Pen(Hex(0x4A5260), 1f);


            // Rings (design 2b): big current, three-digit values one size smaller so they stay inside the ring;
            // temperature in the open gap at the bottom of the ring. No motor labels (position on the frame identifies the motor).
            Value = MakeFont(28f, true); Value3 = MakeFont(23f, true); Temp = MakeFont(15f, true); Label = MakeFont(7f, true);
            Msg = MakeFont(9.5f, true); MsgGrey = MakeFont(9f, false);
            TapeValue = MakeFont(10.5f, true); TapeTemp = MakeFont(9.5f, true); Unit = MakeFont(6.5f, true);

            Center = MakeFormat(StringAlignment.Center);
            Left = MakeFormat(StringAlignment.Near);
            Right = MakeFormat(StringAlignment.Far);
        }

        internal static Color Hex(int rgb) { return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }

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

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            foreach (var p in Outer) p.Dispose();
            foreach (var p in Inner) p.Dispose();
            foreach (var b in ToneBrush) b.Dispose();
            foreach (var d in new IDisposable[] { Bg, Surf, Surf2, T1, T2, T3, MsgRed, White, PinkText, PinkLabel, OnRedTrack, BoxOnRed, OkBrush, AmberZone, RedZone, OkZone,
                Hair, HairArm, TrackOuter, TrackInner, TrackOuterRed, TrackInnerRed, BandAmber, BandRed, Limit, Peak, PeakOnRed, Rim, BoxHair, BoxAmber, Icon, IconPin,
                Value, Value3, Temp, Label, Msg, MsgGrey, TapeValue, TapeTemp, Unit, Center, Left, Right,
                Key, Plate, PlateHot, PlateRim })
                d.Dispose();
        }
    }
}
