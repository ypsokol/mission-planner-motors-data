using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using MotorGuard.Core;

namespace MotorGuard.Plugin
{
    /// <summary>
    /// Paints the window in logical units, 224 wide and 214 high (Rings with 6 or 8 motors: see HeightOf); the caller's scale is applied with a transform.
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
        private RingsPainter[] _rings;   // index = FrameKind
        private TapesPainter _tapes;
        private readonly GraphicsPath _msgPill;
        private readonly GraphicsPath _tile = RoundRect(0, 0, 15, 13, 4);   // hover tile, drawn at a translate
        private float _faultWidth = -1;
        private bool _disposed;

        public Renderer() : this(Palettes.Default) { }

        public Renderer(Palette theme)
        {
            Build(theme);
            _msgPill = RoundRect(6, H - Hdr + 2, W - 12, Hdr - 6, 6);
        }

        private void Build(Palette theme)
        {
            _p = new Paints(theme);
            _rings = Array.ConvertAll(FrameLayout.All, l => new RingsPainter(_p, l));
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
            foreach (var r in oldR) r.Dispose();
            oldT.Dispose(); oldP.Dispose();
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
        public static GraphicsPath WindowShape(float scale, float height)
        {
            return RoundRect(0, 0, (float)Math.Ceiling(W * scale), (float)Math.Ceiling(height * scale), 12 * scale);
        }

        /// <summary>Window height in logical units: Rings depends on the frame, Tapes never changes.</summary>
        public static float HeightOf(DesignKind design, FrameKind frame) { return design == DesignKind.Tapes ? H : FrameLayout.All[(int)frame].Height; }

        // ---------------- hit testing ----------------
        public static float ButtonX(HeaderButton b) { return b == HeaderButton.Close ? W - 15 : b == HeaderButton.Pin ? W - 33 : W - 51; }

        /// <summary>Which header button is under a logical point; None for anything else.</summary>
        public static HeaderButton HitTest(float x, float y)
        {
            if (y < 3 || y > Hdr - 3) return HeaderButton.None;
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
            float h = HeightOf(design, v.Frame);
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
                    g.FillRectangle(keyBrush, -1, -1, W + 2, h + 2);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                }
                else
                {
                    g.FillRectangle(_p.Bg, 0, 0, W, h);
                }
                PaintHeader(g, v, seeThrough);
                if (design == DesignKind.Tapes) _tapes.Paint(g, v, cfg, seeThrough); else _rings[(int)v.Frame].Paint(g, v, cfg);
                g.TranslateTransform(0, h - H);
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
                // defined buttons over the map: each on its own solid round plate, no rim
                for (int b = 0; b < 3; b++)
                {
                    float cx = ButtonX((HeaderButton)b);
                    g.FillEllipse(active == (HeaderButton)b ? _p.PlateHot : _p.Plate, cx - 9, Hdr / 2 - 9, 18, 18);
                }
            }
            else if (active != HeaderButton.None)
            {
                var st0 = g.Save();
                g.TranslateTransform(ButtonX(active) - 7.5f, 4.5f);
                g.FillPath(active == HeaderButton.Close ? _p.CloseHot : _p.Hover, _tile);
                g.Restore(st0);
            }
            float y = Hdr / 2;
            // link dot: green live, yellow stale (packets stopped, or no ESC data), red no link / plugin error
            int tone = v.Fault || v.Link == LinkState.NoLink ? (int)Tone.Red
                : v.Link == LinkState.Lost || v.Message == MessageKind.NoEscData ? (int)Tone.Amber : (int)Tone.Ok;
            g.FillEllipse(tone == (int)Tone.Red ? _p.HaloRed : tone == (int)Tone.Amber ? _p.HaloAmber : _p.HaloOk, 14 - 5.5f, y - 5.5f, 11, 11);
            g.FillEllipse(_p.ToneBrush[tone], 14 - 3f, y - 3f, 6, 6);
            // close
            float x = ButtonX(HeaderButton.Close);
            g.DrawLine(_p.IconClose, x - 3.5f, y - 3.5f, x + 3.5f, y + 3.5f);
            g.DrawLine(_p.IconClose, x - 3.5f, y + 3.5f, x + 3.5f, y - 3.5f);
            // pin: upright; head fills and the whole pin turns green when pinned on top
            x = ButtonX(HeaderButton.Pin);
            var pen = v.Pinned ? _p.IconPin : _p.Icon;
            if (v.Pinned) g.FillEllipse(_p.OkBrush, x - 2.4f, y - 5.5f, 4.8f, 4.8f);
            g.DrawEllipse(pen, x - 2.4f, y - 5.5f, 4.8f, 4.8f);
            g.DrawLine(pen, x - 3.5f, y + 0.5f, x + 3.5f, y + 0.5f);
            g.DrawLine(pen, x, y - 0.7f, x, y + 5.5f);
            // menu
            x = ButtonX(HeaderButton.Menu);
            for (int i = -1; i <= 1; i++) g.FillEllipse(_p.IconBrush, x + i * 4 - 1.3f, y - 1.3f, 2.6f, 2.6f);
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
                g.DrawString(FaultText, _p.MsgGrey, seeThrough ? _p.T1 : _p.T2, new RectangleF(26, y0 - 2.7f, W - 40, Hdr), _p.Left);
                return;
            }
            // grey statuses (No link, No ESC data) are shown by the header dot only; only the red alarms get a strip
            if (v.Message == MessageKind.None || !MotorEngine.IsRed(v.Message)) return;
            string text = MotorEngine.MessageText(v.Message);
            g.FillPath(_p.MsgRed, _msgPill);
            g.FillEllipse(_p.White, 14, y0 + Hdr / 2 - 4, 6, 6);
            g.DrawString(text, _p.Msg, _p.White, new RectangleF(26, y0 - 2.7f, W - 40, Hdr), _p.Left);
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
            foreach (var r in _rings) r.Dispose();
            _tapes.Dispose();
            _msgPill.Dispose();
            _tile.Dispose();
            _p.Dispose();
        }
    }
}
