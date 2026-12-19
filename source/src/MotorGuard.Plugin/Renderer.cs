using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using MotorGuard.Core;

namespace MotorGuard.Plugin
{
    /// <summary>
    /// Paints both designs in logical 224 x 214 units; the caller's scale is applied with a transform.
    /// All GDI objects are created once in the constructor, so painting never allocates.
    /// </summary>
    internal sealed class Renderer : IDisposable
    {
        public const float W = 224, H = 214, Hdr = 22;
        public const float CautionFraction = 0.75f;

        /// <summary>
        /// See-through colour of the interface window (Form.TransparencyKey). Near-black, so smoothed edges blend
        /// into a dark outline. Nothing in the interface is ever drawn in this colour (UI test proves it).
        /// </summary>
        public static readonly Color Key = Color.FromArgb(255, 0x0B, 0x0C, 0x0E);
        public static readonly Color Background = Color.FromArgb(255, 0x12, 0x14, 0x18);
        public const string FaultText = "Plugin error, see log";

        // Quad X: index 0..3 = M1..M4. Offsets from the frame centre (x right, y down).
        private static readonly int[] Dx = { 1, -1, -1, 1 };
        private static readonly int[] Dy = { -1, 1, -1, 1 };
        private static readonly int[] TapeOrder = { 2, 0, 1, 3 }; // left to right: M3 M1 M2 M4 (front pair first)
        private const float Cx0 = W / 2, Cy0 = Hdr + 84, Arm = 56, ArmY = 41, R = 33;
        private const float TapeTop = Hdr + 22, TapeBot = Hdr + 116;

        private static readonly string[] Labels = { "M1", "M2", "M3", "M4" };

        private enum Tone { Ok = 0, Amber = 1, Red = 2, OkOnRed = 3, AmberOnRed = 4, RedOnRed = 5, Grey = 6 }

        private static readonly Color Bg = Hex(0x121418), Surf = Hex(0x1A1D23), Surf2 = Hex(0x20242B), Hair = Hex(0x2C313A);
        private static readonly Color T1 = Hex(0xECEFF3), T2 = Hex(0x8D96A3), T3 = Hex(0x5A6270);
        private static readonly Color Ok = Hex(0x3DBE84), Amber = Hex(0xF5B53D), Red = Hex(0xF0544C);
        private static readonly Color MsgRed = Hex(0xC7313A), Rim = Hex(0xFF5A5F), PinkText = Hex(0xFFD3CC), PinkLabel = Hex(0xFFB3AA);
        private static readonly Color[] ToneColors =
        {
            Ok, Amber, Red, Hex(0x5EE0A2), Hex(0xFFC64D), Hex(0xFFE1DC), T3
        };

        private readonly Pen[] _outer = new Pen[7], _inner = new Pen[7];
        private readonly SolidBrush[] _tone = new SolidBrush[7];
        private readonly SolidBrush _bg, _surf, _surf2, _t1, _t2, _t3, _msgRed, _white, _pinkText, _pinkLabel, _onRedTrack, _boxOnRed, _okBrush, _amberZone, _redZone, _okZone;
        private readonly Pen _hair, _hairArm, _trackOuter, _trackInner, _trackOuterRed, _trackInnerRed, _bandAmber, _bandRed,
            _limit, _peak, _peakOnRed, _rim, _boxHair, _boxAmber, _icon, _iconPin, _ring;
        private readonly Brush[] _ringGlow = new Brush[4];
        private readonly Brush[] _tapeGlow = new Brush[4];
        private readonly GraphicsPath[] _tapeGlowPath = new GraphicsPath[4];
        private readonly GraphicsPath _body, _msgPill;
        private readonly Font _value, _value3, _temp, _label, _msg, _msgGrey, _tapeValue, _tapeTemp, _unit;
        private readonly StringFormat _center, _left, _right;
        private readonly SolidBrush _key, _plate, _plateHot;
        private readonly Pen _plateRim;
        private readonly float[] _statusWidth = new float[8];   // cached text widths for the status plate
        private float _faultWidth = -1;
        private readonly PointF[] _nose = new PointF[3];
        private readonly PointF[] _tri = new PointF[3];
        private bool _disposed;

        public Renderer()
        {
            for (int i = 0; i < 7; i++)
            {
                _outer[i] = new Pen(ToneColors[i], 5f);
                _inner[i] = new Pen(ToneColors[i], 2.5f);
                _tone[i] = new SolidBrush(ToneColors[i]);
            }
            _bg = new SolidBrush(Bg); _surf = new SolidBrush(Surf); _surf2 = new SolidBrush(Surf2);
            _t1 = new SolidBrush(T1); _t2 = new SolidBrush(T2); _t3 = new SolidBrush(T3);
            _msgRed = new SolidBrush(MsgRed); _white = new SolidBrush(Color.White);
            _pinkText = new SolidBrush(PinkText); _pinkLabel = new SolidBrush(PinkLabel);
            _onRedTrack = new SolidBrush(Color.FromArgb(90, 0, 0, 0));
            _boxOnRed = new SolidBrush(Color.FromArgb(72, 0, 0, 0));
            _okBrush = new SolidBrush(Ok);
            _okZone = new SolidBrush(Color.FromArgb(140, Ok));
            _amberZone = new SolidBrush(Color.FromArgb(204, Amber));
            _redZone = new SolidBrush(Color.FromArgb(217, Red));

            _hair = new Pen(Hair, 1f);
            _hairArm = new Pen(Hair, 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            _trackOuter = new Pen(Surf2, 5f); _trackInner = new Pen(Surf2, 2.5f);
            _trackOuterRed = new Pen(Color.FromArgb(90, 0, 0, 0), 5f); _trackInnerRed = new Pen(Color.FromArgb(90, 0, 0, 0), 2.5f);
            _bandAmber = new Pen(Color.FromArgb(180, Amber), 1f); _bandRed = new Pen(Color.FromArgb(204, Red), 1f);
            _limit = new Pen(T1, 1.4f);
            _peak = new Pen(Color.FromArgb(140, T1), 1f); _peakOnRed = new Pen(Color.White, 1f);
            _rim = new Pen(Rim, 1.2f);
            _boxHair = new Pen(Hair, 1f); _boxAmber = new Pen(Amber, 1f);
            _icon = new Pen(T2, 1.3f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            _iconPin = new Pen(Ok, 1.3f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            _ring = new Pen(Hair, 1f);
            _key = new SolidBrush(Key);
            _plate = new SolidBrush(Hex(0x1E2229));
            _plateHot = new SolidBrush(Hex(0x2C323C));
            _plateRim = new Pen(Hex(0x4A5260), 1f);
            for (int i = 0; i < _statusWidth.Length; i++) _statusWidth[i] = -1;

            for (int i = 0; i < 4; i++)
            {
                float cx = Cx0 + Dx[i] * Arm, cy = Cy0 + Dy[i] * ArmY, r = R + 4.5f;
                var p = new GraphicsPath();
                p.AddEllipse(cx - r, cy - r, 2 * r, 2 * r);
                var pg = new PathGradientBrush(p)
                {
                    CenterPoint = new PointF(cx, cy - r * 0.25f),
                    CenterColor = Hex(0x8E2430),
                    SurroundColors = new[] { Hex(0x3E0B10) }
                };
                pg.Blend = new Blend { Factors = new[] { 0f, 0.55f, 1f }, Positions = new[] { 0f, 0.25f, 1f } };
                _ringGlow[i] = pg;
                p.Dispose();

                float x = 10 + i * 52 - 3;
                _tapeGlowPath[i] = RoundRect(x, Hdr + 4, 50, 161, 7);
                _tapeGlow[i] = new LinearGradientBrush(new PointF(0, Hdr + 4), new PointF(0, Hdr + 165), Hex(0x8E2430), Hex(0x400C11));
            }
            _body = RoundRect(Cx0 - 9, Cy0 - 14, 18, 28, 4);
            _msgPill = RoundRect(6, H - Hdr + 2, W - 12, Hdr - 6, 6);

            // Rings (design 2b): big current, three-digit values one size smaller so they stay inside the ring;
            // temperature in the open gap at the bottom of the ring. No motor labels (position on the frame identifies the motor).
            _value = MakeFont(28f, true); _value3 = MakeFont(23f, true); _temp = MakeFont(15f, true); _label = MakeFont(7f, true);
            _msg = MakeFont(9.5f, true); _msgGrey = MakeFont(9f, false);
            _tapeValue = MakeFont(10.5f, true); _tapeTemp = MakeFont(9.5f, true); _unit = MakeFont(6.5f, true);

            _center = MakeFormat(StringAlignment.Center);
            _left = MakeFormat(StringAlignment.Near);
            _right = MakeFormat(StringAlignment.Far);
        }

        private static Color Hex(int rgb) { return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }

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

        private static GraphicsPath RoundRect(float x, float y, float w, float h, float r)
        {
            var p = new GraphicsPath();
            float d = 2 * r;
            p.AddArc(x, y, d, d, 180, 90);
            p.AddArc(x + w - d, y, d, d, 270, 90);
            p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            p.AddArc(x, y + h - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        /// <summary>Rounded window outline in device pixels (for the window region).</summary>
        public static GraphicsPath WindowShape(float scale)
        {
            return RoundRect(0, 0, (float)Math.Ceiling(W * scale), (float)Math.Ceiling(H * scale), 12 * scale);
        }

        // ---------------- hit testing ----------------
        public static float ButtonX(HeaderButton b) { return b == HeaderButton.Close ? W - 14 : b == HeaderButton.Pin ? W - 34 : W - 54; }

        /// <summary>Which header button is under a logical point; None for anything else.</summary>
        public static HeaderButton HitTest(float x, float y)
        {
            if (y < 2 || y > Hdr - 2) return HeaderButton.None;
            for (int b = 0; b < 3; b++)
            {
                float cx = ButtonX((HeaderButton)b);
                if (x >= cx - 9 && x <= cx + 9) return (HeaderButton)b;
            }
            return HeaderButton.None;
        }

        // ---------------- painting ----------------
        public void Paint(Graphics g, float scale, DesignKind design, ViewState v, Config cfg)
        {
            Paint(g, scale, design, v, cfg, cfg.SeeThrough, _key);
        }

        /// <summary>
        /// seeThrough: the background is the key colour (made see-through by the window), the header line is dropped,
        /// and buttons and grey status text get their own solid plates. keyBrush is replaceable only for tests.
        /// </summary>
        internal void Paint(Graphics g, float scale, DesignKind design, ViewState v, Config cfg, bool seeThrough, Brush keyBrush)
        {
            if (_disposed) return;
            var saved = g.Save();
            try
            {
                g.ScaleTransform(scale, scale);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                if (seeThrough)
                {
                    // no smoothing on the key fill: its edge must stay exactly the key colour
                    g.SmoothingMode = SmoothingMode.None;
                    g.FillRectangle(keyBrush, -1, -1, W + 2, H + 2);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                }
                else
                {
                    g.FillRectangle(_bg, 0, 0, W, H);
                    g.DrawLine(_hair, 10, Hdr, W - 10, Hdr);
                }
                PaintHeader(g, v, seeThrough);
                if (design == DesignKind.Tapes) PaintTapes(g, v, cfg, seeThrough); else PaintRings(g, v, cfg);
                PaintMessage(g, v, seeThrough);
            }
            finally
            {
                g.Restore(saved);
            }
        }

        private void PaintHeader(Graphics g, ViewState v, bool seeThrough)
        {
            var active = v.Pressed != HeaderButton.None ? v.Pressed : v.Hover;
            if (seeThrough)
            {
                // defined buttons over the map: each on its own solid round plate with a light rim
                for (int b = 0; b < 3; b++)
                {
                    float cx = ButtonX((HeaderButton)b);
                    g.FillEllipse(active == (HeaderButton)b ? _plateHot : _plate, cx - 9, Hdr / 2 - 9, 18, 18);
                    g.DrawEllipse(_plateRim, cx - 9, Hdr / 2 - 9, 18, 18);
                }
            }
            else if (active != HeaderButton.None)
            {
                float cx = ButtonX(active);
                g.FillRectangle(_surf2, cx - 9, 3, 18, 16);
            }
            float y = Hdr / 2;
            // close
            float x = ButtonX(HeaderButton.Close);
            g.DrawLine(_icon, x - 3.2f, y - 3.2f, x + 3.2f, y + 3.2f);
            g.DrawLine(_icon, x - 3.2f, y + 3.2f, x + 3.2f, y - 3.2f);
            // pin: a push-pin tilted 45 degrees, filled green when pinned on top
            x = ButtonX(HeaderButton.Pin);
            var st = g.Save();
            g.TranslateTransform(x, y);
            g.RotateTransform(45);
            var pen = v.Pinned ? _iconPin : _icon;
            if (v.Pinned) g.FillRectangle(_okBrush, -2.4f, -5f, 4.8f, 5.2f);
            else g.DrawRectangle(pen, -2.4f, -5f, 4.8f, 5.2f);
            g.DrawLine(pen, -4f, 0.4f, 4f, 0.4f);
            g.DrawLine(pen, 0f, 0.4f, 0f, 5f);
            g.Restore(st);
            // menu
            x = ButtonX(HeaderButton.Menu);
            for (int i = -1; i <= 1; i++) g.FillEllipse(_t2, x + i * 4 - 1.15f, y - 1.15f, 2.3f, 2.3f);
        }

        private void PaintMessage(Graphics g, ViewState v, bool seeThrough)
        {
            float y0 = H - Hdr;
            if (v.Fault)
            {
                if (seeThrough)
                {
                    if (_faultWidth < 0) _faultWidth = g.MeasureString(FaultText, _msgGrey).Width;
                    StatusPlate(g, y0, _faultWidth);
                }
                g.FillEllipse(_t3, 14, y0 + Hdr / 2 - 4, 6, 6);
                g.DrawString(FaultText, _msgGrey, seeThrough ? _t1 : _t2, new RectangleF(26, y0, W - 40, Hdr - 2), _left);
                return;
            }
            if (v.Message == MessageKind.None) return;
            string text = MotorEngine.MessageText(v.Message);
            if (MotorEngine.IsRed(v.Message))
            {
                g.FillPath(_msgRed, _msgPill);
                g.FillEllipse(_white, 14, y0 + Hdr / 2 - 4, 6, 6);
                g.DrawString(text, _msg, _white, new RectangleF(26, y0 + 1, W - 40, Hdr - 4), _left);
            }
            else
            {
                if (seeThrough)
                {
                    int k = (int)v.Message;
                    if ((uint)k < _statusWidth.Length)
                    {
                        if (_statusWidth[k] < 0) _statusWidth[k] = g.MeasureString(text, _msgGrey).Width;  // once per text
                        StatusPlate(g, y0, _statusWidth[k]);
                    }
                }
                g.FillEllipse(_t3, 14, y0 + Hdr / 2 - 4, 6, 6);
                g.DrawString(text, _msgGrey, seeThrough ? _t1 : _t2, new RectangleF(26, y0, W - 40, Hdr - 2), _left);
            }
        }

        private void StatusPlate(Graphics g, float y0, float textWidth)
        {
            float w = Math.Min(textWidth + 26, W - 16);
            g.FillRectangle(_plate, 8, y0 + 2, w, Hdr - 6);
            g.DrawRectangle(_plateRim, 8, y0 + 2, w, Hdr - 6);
        }

        private static Tone ToneOf(int v, double limit, bool onRed, bool grey)
        {
            if (grey) return Tone.Grey;
            Tone t = v == ViewState.Unknown ? Tone.Ok : v > limit ? Tone.Red : v >= limit * CautionFraction ? Tone.Amber : Tone.Ok;
            return onRed ? (Tone)((int)t + 3) : t;
        }

        private static float CurrentFull(Config c) { return (float)Math.Max(c.ThrustLossA * 1.05, c.OverloadA * 1.25); }
        private static float TempFull(Config c) { return (float)(c.OverheatC * 1.25); }

        // ---------------- rings ----------------
        private const float A0 = 135f, Sweep = 270f;

        private static float Ang(float value, float full)
        {
            if (value < 0) value = 0;
            if (value > full) value = full;
            return A0 + Sweep * value / full;
        }

        private void PaintRings(Graphics g, ViewState v, Config cfg)
        {
            bool grey = v.Dim == Dim.Grey;
            float cFull = CurrentFull(cfg), tFull = TempFull(cfg);
            for (int i = 0; i < 4; i++) g.DrawLine(_hairArm, Cx0, Cy0, Cx0 + Dx[i] * Arm, Cy0 + Dy[i] * 38);
            g.FillPath(_surf2, _body);
            g.DrawPath(_hair, _body);
            _nose[0] = new PointF(Cx0, Cy0 - 10); _nose[1] = new PointF(Cx0 - 4, Cy0 - 4); _nose[2] = new PointF(Cx0 + 4, Cy0 - 4);
            g.FillPolygon(_t2, _nose);

            for (int i = 0; i < 4; i++)
            {
                float cx = Cx0 + Dx[i] * Arm, cy = Cy0 + Dy[i] * ArmY;
                bool red = (v.AlarmMask & (1 << i)) != 0;
                if (red)
                {
                    g.FillEllipse(_ringGlow[i], cx - R - 4.5f, cy - R - 4.5f, 2 * R + 9, 2 * R + 9);
                    g.DrawEllipse(_rim, cx - R - 4f, cy - R - 4f, 2 * R + 8, 2 * R + 8);
                }
                else g.FillEllipse(_surf, cx - R - 4, cy - R - 4, 2 * R + 8, 2 * R + 8);

                Arc(g, red ? _trackOuterRed : _trackOuter, cx, cy, R, A0, Sweep);
                Arc(g, red ? _trackInnerRed : _trackInner, cx, cy, R - 7, A0, Sweep);
                if (!red)
                {
                    float ca = Ang((float)(cfg.OverloadA * CautionFraction), cFull), la = Ang((float)cfg.OverloadA, cFull);
                    Arc(g, _bandAmber, cx, cy, R + 3.2f, ca, la - ca);
                    Arc(g, _bandRed, cx, cy, R + 3.2f, la, A0 + Sweep - la);
                }

                int c = v.Curr[i], t = v.Temp[i];
                if (c != ViewState.Unknown) Arc(g, _outer[(int)ToneOf(c, cfg.OverloadA, red, grey)], cx, cy, R, A0, Ang(c, cFull) - A0);
                if (t != ViewState.Unknown) Arc(g, _inner[(int)ToneOf(t, cfg.OverheatC, red, grey)], cx, cy, R - 7, A0, Ang(t, tFull) - A0);

                Tick(g, _limit, cx, cy, Ang((float)cfg.OverloadA, cFull), R - 9, R + 4);
                if (v.Peak[i] != ViewState.Unknown) Tick(g, red ? _peakOnRed : _peak, cx, cy, Ang(v.Peak[i], cFull), R - 2.5f, R + 2.5f);

                Brush valueBrush = grey ? _t3 : red ? _white : _t1;
                Brush tempBrush = grey ? _t3 : red ? _pinkText : t != ViewState.Unknown && t >= cfg.OverheatC * CautionFraction ? _tone[(int)ToneOf(t, cfg.OverheatC, false, false)] : _t2;
                var valueFont = c != ViewState.Unknown && c >= 100 ? _value3 : _value;
                g.DrawString(NumberText.Of(c), valueFont, valueBrush, new RectangleF(cx - 32, cy - 22, 64, 40), _center);
                g.DrawString(NumberText.Deg(t), _temp, tempBrush, new RectangleF(cx - 30, cy + R - 16, 60, 24), _center);
            }
        }

        private static void Arc(Graphics g, Pen p, float cx, float cy, float r, float start, float sweep)
        {
            if (sweep < 0.5f) return;
            g.DrawArc(p, cx - r, cy - r, 2 * r, 2 * r, start, sweep);
        }

        private static void Tick(Graphics g, Pen p, float cx, float cy, float angDeg, float r0, float r1)
        {
            double a = angDeg * Math.PI / 180.0;
            float cos = (float)Math.Cos(a), sin = (float)Math.Sin(a);
            g.DrawLine(p, cx + cos * r0, cy + sin * r0, cx + cos * r1, cy + sin * r1);
        }

        // ---------------- tapes ----------------
        private static float TapeY(float v, float full)
        {
            if (v < 0) v = 0;
            if (v > full) v = full;
            return TapeBot - (TapeBot - TapeTop) * v / full;
        }

        private void PaintTapes(Graphics g, ViewState v, Config cfg, bool seeThrough)
        {
            bool grey = v.Dim == Dim.Grey;
            float cFull = CurrentFull(cfg), tFull = TempFull(cfg);
            float yLim = TapeY((float)cfg.OverloadA, cFull), yCau = TapeY((float)(cfg.OverloadA * CautionFraction), cFull);
            for (int col = 0; col < 4; col++)
            {
                int i = TapeOrder[col];
                float x = 10 + col * 52;
                bool red = (v.AlarmMask & (1 << i)) != 0;
                if (red)
                {
                    g.FillPath(_tapeGlow[col], _tapeGlowPath[col]);
                    g.DrawPath(_rim, _tapeGlowPath[col]);
                }
                if (seeThrough && !red)
                {
                    // over the map: label on its own plate, brighter text
                    g.FillRectangle(_plate, x + 9, Hdr + 7, 26, 12);
                    g.DrawRectangle(_plateRim, x + 9, Hdr + 7, 26, 12);
                }
                g.DrawString(Labels[i], _label, red ? _pinkLabel : seeThrough ? _t1 : _t2, new RectangleF(x - 2, Hdr + 5, 48, 16), _center);
                if (!red)
                {
                    g.FillRectangle(_okZone, x, yCau, 2, TapeBot - yCau);
                    g.FillRectangle(_amberZone, x, yLim, 2, yCau - yLim);
                    g.FillRectangle(_redZone, x, TapeTop, 2, yLim - TapeTop);
                }
                var track = red ? (Brush)_onRedTrack : _surf;
                g.FillRectangle(track, x + 6, TapeTop, 16, TapeBot - TapeTop);
                g.FillRectangle(track, x + 25, TapeTop, 10, TapeBot - TapeTop);

                int c = v.Curr[i], t = v.Temp[i];
                if (c != ViewState.Unknown)
                {
                    float y = TapeY(c, cFull);
                    g.FillRectangle(_tone[(int)ToneOf(c, cfg.OverloadA, red, grey)], x + 6, y, 16, TapeBot - y);
                }
                if (t != ViewState.Unknown)
                {
                    float y = TapeY(t, tFull);
                    g.FillRectangle(_tone[(int)ToneOf(t, cfg.OverheatC, red, grey)], x + 25, y, 10, TapeBot - y);
                }
                if (v.Peak[i] != ViewState.Unknown)
                {
                    float py = TapeY(v.Peak[i], cFull);
                    _tri[0] = new PointF(x + 22, py); _tri[1] = new PointF(x + 25.5f, py - 2.5f); _tri[2] = new PointF(x + 25.5f, py + 2.5f);
                    g.FillPolygon(red ? _white : _t2, _tri);
                }
                g.DrawLine(_limit, x - 1, yLim, x + 38, yLim);

                Box(g, x, TapeBot + 6, c, cfg.OverloadA, red, grey, false, seeThrough);
                Box(g, x, TapeBot + 25, t, cfg.OverheatC, red, grey, true, seeThrough);
            }
        }

        private void Box(Graphics g, float x, float y, int value, double limit, bool red, bool grey, bool isTemp, bool seeThrough)
        {
            Brush text;
            if (red)
            {
                g.FillRectangle(_boxOnRed, x, y, 44, 16);
                text = grey ? _t3 : value != ViewState.Unknown && value > limit ? _white : _pinkText;
            }
            else
            {
                bool caution = !grey && value != ViewState.Unknown && value >= limit * CautionFraction;
                if (seeThrough) g.FillRectangle(_plate, x, y, 44, 16);   // solid readout over the map
                g.DrawRectangle(caution ? _boxAmber : seeThrough ? _plateRim : _boxHair, x + 0.5f, y + 0.5f, 43, 15);
                text = grey ? _t3 : caution ? _tone[(int)Tone.Amber] : _t1;
            }
            g.DrawString(NumberText.Of(value), isTemp ? _tapeTemp : _tapeValue, text, new RectangleF(x, y - 2, 31, 20), _right);
            g.DrawString(isTemp ? "°" : "A", _unit, red ? _pinkLabel : _t3, new RectangleF(x + 32, y - 1, 10, 20), _left);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            foreach (var p in _outer) p.Dispose();
            foreach (var p in _inner) p.Dispose();
            foreach (var b in _tone) b.Dispose();
            foreach (var b in _ringGlow) b.Dispose();
            foreach (var b in _tapeGlow) b.Dispose();
            foreach (var p in _tapeGlowPath) p.Dispose();
            _body.Dispose();
            _msgPill.Dispose();
            _key.Dispose(); _plate.Dispose(); _plateHot.Dispose(); _plateRim.Dispose();
            foreach (var d in new IDisposable[] { _bg, _surf, _surf2, _t1, _t2, _t3, _msgRed, _white, _pinkText, _pinkLabel, _onRedTrack, _boxOnRed, _okBrush, _amberZone, _redZone, _okZone,
                _hair, _hairArm, _trackOuter, _trackInner, _trackOuterRed, _trackInnerRed, _bandAmber, _bandRed, _limit, _peak, _peakOnRed, _rim, _boxHair, _boxAmber, _icon, _iconPin, _ring,
                _value, _value3, _temp, _label, _msg, _msgGrey, _tapeValue, _tapeTemp, _unit, _center, _left, _right })
                d.Dispose();
        }
    }
}
