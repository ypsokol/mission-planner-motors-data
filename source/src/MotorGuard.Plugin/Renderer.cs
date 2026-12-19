using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using MotorGuard.Core;

namespace MotorGuard.Plugin
{
    /// <summary>
    /// Paints the window in logical 224 x 214 units; the caller's scale is applied with a transform.
    /// Draws the shared parts (background, header, message strip) and hands the body to the Rings or Tapes painter.
    /// All GDI objects are created once (Palette and the painters), so painting never allocates.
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
        /// <summary>Window background of the default theme (a window shows its own theme's background).</summary>
        public static Color Background { get { return Palettes.Default.Background; } }
        public const string FaultText = "Plugin error, see log";

        private Paints _p;
        private RingsPainter _rings;
        private TapesPainter _tapes;
        private readonly GraphicsPath _msgPill;
        private readonly float[] _statusWidth = new float[8];   // cached text widths for the status plate
        private float _faultWidth = -1;
        private bool _disposed;

        public Renderer() : this(Palettes.Default) { }

        public Renderer(Palette theme)
        {
            Build(theme);
            for (int i = 0; i < _statusWidth.Length; i++) _statusWidth[i] = -1;
            _msgPill = RoundRect(6, H - Hdr + 2, W - 12, Hdr - 6, 6);
        }

        private void Build(Palette theme)
        {
            _p = new Paints(theme);
            _rings = new RingsPainter(_p);
            _tapes = new TapesPainter(_p);
        }

        internal Paints PaintsForTest { get { return _p; } }

        /// <summary>The theme in use.</summary>
        public Palette Theme { get { return _p.Theme; } }

        /// <summary>Switches colours: builds the new paint objects first, then disposes the old ones. UI thread only, like painting.</summary>
        public void SetTheme(Palette theme)
        {
            if (_disposed || theme == null || ReferenceEquals(theme, _p.Theme)) return;
            var oldP = _p; var oldR = _rings; var oldT = _tapes;
            Build(theme);
            oldR.Dispose(); oldT.Dispose(); oldP.Dispose();
        }

        internal static GraphicsPath RoundRect(float x, float y, float w, float h, float r)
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
            Paint(g, scale, design, v, cfg, cfg.SeeThrough, _p.Key);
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
                    g.FillRectangle(_p.Bg, 0, 0, W, H);
                    g.DrawLine(_p.Hair, 10, Hdr, W - 10, Hdr);
                }
                PaintHeader(g, v, seeThrough);
                if (design == DesignKind.Tapes) _tapes.Paint(g, v, cfg, seeThrough); else _rings.Paint(g, v, cfg);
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
                    g.FillEllipse(active == (HeaderButton)b ? _p.PlateHot : _p.Plate, cx - 9, Hdr / 2 - 9, 18, 18);
                    g.DrawEllipse(_p.PlateRim, cx - 9, Hdr / 2 - 9, 18, 18);
                }
            }
            else if (active != HeaderButton.None)
            {
                float cx = ButtonX(active);
                g.FillRectangle(_p.Hover, cx - 9, 3, 18, 16);
            }
            float y = Hdr / 2;
            // close
            float x = ButtonX(HeaderButton.Close);
            g.DrawLine(_p.Icon, x - 3.2f, y - 3.2f, x + 3.2f, y + 3.2f);
            g.DrawLine(_p.Icon, x - 3.2f, y + 3.2f, x + 3.2f, y - 3.2f);
            // pin: a push-pin tilted 45 degrees, filled green when pinned on top
            x = ButtonX(HeaderButton.Pin);
            var st = g.Save();
            g.TranslateTransform(x, y);
            g.RotateTransform(45);
            var pen = v.Pinned ? _p.IconPin : _p.Icon;
            if (v.Pinned) g.FillRectangle(_p.OkBrush, -2.4f, -5f, 4.8f, 5.2f);
            else g.DrawRectangle(pen, -2.4f, -5f, 4.8f, 5.2f);
            g.DrawLine(pen, -4f, 0.4f, 4f, 0.4f);
            g.DrawLine(pen, 0f, 0.4f, 0f, 5f);
            g.Restore(st);
            // menu
            x = ButtonX(HeaderButton.Menu);
            for (int i = -1; i <= 1; i++) g.FillEllipse(_p.T2, x + i * 4 - 1.15f, y - 1.15f, 2.3f, 2.3f);
        }

        private void PaintMessage(Graphics g, ViewState v, bool seeThrough)
        {
            float y0 = H - Hdr;
            if (v.Fault)
            {
                if (seeThrough)
                {
                    if (_faultWidth < 0) _faultWidth = g.MeasureString(FaultText, _p.MsgGrey).Width;
                    StatusPlate(g, y0, _faultWidth);
                }
                g.FillEllipse(_p.T3, 14, y0 + Hdr / 2 - 4, 6, 6);
                g.DrawString(FaultText, _p.MsgGrey, seeThrough ? _p.T1 : _p.T2, new RectangleF(26, y0, W - 40, Hdr - 2), _p.Left);
                return;
            }
            if (v.Message == MessageKind.None) return;
            string text = MotorEngine.MessageText(v.Message);
            if (MotorEngine.IsRed(v.Message))
            {
                g.FillPath(_p.MsgRed, _msgPill);
                g.FillEllipse(_p.White, 14, y0 + Hdr / 2 - 4, 6, 6);
                g.DrawString(text, _p.Msg, _p.White, new RectangleF(26, y0 + 1, W - 40, Hdr - 4), _p.Left);
            }
            else
            {
                if (seeThrough)
                {
                    int k = (int)v.Message;
                    if ((uint)k < _statusWidth.Length)
                    {
                        if (_statusWidth[k] < 0) _statusWidth[k] = g.MeasureString(text, _p.MsgGrey).Width;  // once per text
                        StatusPlate(g, y0, _statusWidth[k]);
                    }
                }
                g.FillEllipse(_p.T3, 14, y0 + Hdr / 2 - 4, 6, 6);
                g.DrawString(text, _p.MsgGrey, seeThrough ? _p.T1 : _p.T2, new RectangleF(26, y0, W - 40, Hdr - 2), _p.Left);
            }
        }

        private void StatusPlate(Graphics g, float y0, float textWidth)
        {
            float w = Math.Min(textWidth + 26, W - 16);
            g.FillRectangle(_p.Plate, 8, y0 + 2, w, Hdr - 6);
            g.DrawRectangle(_p.PlateRim, 8, y0 + 2, w, Hdr - 6);
        }

        internal static Tone ToneOf(int v, double limit, bool onRed, bool grey)
        {
            if (grey) return Tone.Grey;
            Tone t = v == ViewState.Unknown ? Tone.Ok : v > limit ? Tone.Red : v >= limit * CautionFraction ? Tone.Amber : Tone.Ok;
            return onRed ? (Tone)((int)t + 3) : t;
        }

        internal static float CurrentFull(Config c) { return (float)Math.Max(c.ThrustLossA * 1.05, c.OverloadA * 1.25); }
        internal static float TempFull(Config c) { return (float)(c.OverheatC * 1.25); }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _rings.Dispose();
            _tapes.Dispose();
            _msgPill.Dispose();
            _p.Dispose();
        }
    }
}
