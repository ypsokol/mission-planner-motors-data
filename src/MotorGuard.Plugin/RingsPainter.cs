using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using MotorGuard.Core;
using static MotorGuard.Plugin.Renderer;

namespace MotorGuard.Plugin
{
    /// <summary>The Rings design: one ring per motor, placed around the frame by a FrameLayout.</summary>
    internal sealed class RingsPainter : IDisposable
    {
        private const float Cx0 = W / 2, Cy0 = Hdr + 84, R = 33;

        private readonly Paints _p;
        private readonly FrameLayout _l;
        private readonly int _n;
        private readonly Brush[] _ringGlow;
        private readonly PointF[] _mark = new PointF[3];
        private readonly GraphicsPath _body;
        private readonly PointF[] _nose = new PointF[3];

        public RingsPainter(Paints palette, FrameLayout layout)
        {
            _p = palette; _l = layout; _n = layout.X.Length;
            _ringGlow = new Brush[_n];
            for (int i = 0; i < _n; i++)
            {
                float cx = Cx0 + _l.X[i], cy = Cy0 + _l.Y[i], r = R + 4.5f;
                var p = new GraphicsPath();
                p.AddEllipse(cx - r, cy - r, 2 * r, 2 * r);
                var pg = new PathGradientBrush(p)
                {
                    CenterPoint = new PointF(cx, cy - r * 0.25f),
                    CenterColor = _p.Theme.AlarmGlowTop,
                    SurroundColors = new[] { _p.Theme.AlarmGlowBottom }
                };
                pg.Blend = new Blend { Factors = new[] { 0f, 0.55f, 1f }, Positions = new[] { 0f, 0.25f, 1f } };
                _ringGlow[i] = pg;
                p.Dispose();
            }
            _body = RoundRect(Cx0 - 9, Cy0 - 14, 18, 28, 4);
        }

        // ---------------- rings ----------------
        private const float A0 = 135f, Sweep = 270f;

        private static float Ang(float value, float full)
        {
            if (value < 0) value = 0;
            if (value > full) value = full;
            return A0 + Sweep * value / full;
        }

        public void Paint(Graphics g, ViewState v, Config cfg)
        {
            bool grey = v.Dim == Dim.Grey;
            float cFull = CurrentFull(cfg), tFull = TempFull(cfg);
            var saved = g.Save();
            g.TranslateTransform(Cx0 * (1 - _l.Scale), _l.CentreY - Cy0 * _l.Scale);
            g.ScaleTransform(_l.Scale, _l.Scale);
            for (int i = _l.Coax ? 4 : 0; i < _n; i++) g.DrawLine(_p.HairArm, Cx0, Cy0, Cx0 + _l.X[i], Cy0 + _l.Y[i] * 38 / 41);
            g.FillPath(_p.Surf2, _body);
            g.DrawPath(_p.Hair, _body);
            _nose[0] = new PointF(Cx0, Cy0 - 10); _nose[1] = new PointF(Cx0 - 4, Cy0 - 4); _nose[2] = new PointF(Cx0 + 4, Cy0 - 4);
            g.FillPolygon(_p.T2, _nose);

            for (int i = 0; i < _n; i++)
            {
                float cx = Cx0 + _l.X[i], cy = Cy0 + _l.Y[i];
                bool red = (v.AlarmMask & (1 << i)) != 0;
                if (red)
                {
                    g.FillEllipse(_ringGlow[i], cx - R - 4.5f, cy - R - 4.5f, 2 * R + 9, 2 * R + 9);
                    g.DrawEllipse(_p.Rim, cx - R - 4f, cy - R - 4f, 2 * R + 8, 2 * R + 8);
                }
                else g.FillEllipse(_p.Surf, cx - R - 4, cy - R - 4, 2 * R + 8, 2 * R + 8);

                Arc(g, red ? _p.TrackOuterRed : _p.TrackOuter, cx, cy, R, A0, Sweep);
                Arc(g, red ? _p.TrackInnerRed : _p.TrackInner, cx, cy, R - 7, A0, Sweep);
                if (!red)
                {
                    float ca = Ang((float)(cfg.OverloadA * CautionFraction), cFull), la = Ang((float)cfg.OverloadA, cFull);
                    Arc(g, _p.BandAmber, cx, cy, R + 3.2f, ca, la - ca);
                    Arc(g, _p.BandRed, cx, cy, R + 3.2f, la, A0 + Sweep - la);
                }

                int c = v.Curr[i], t = v.Temp[i];
                if (c != ViewState.Unknown) Arc(g, _p.Outer[(int)ToneOf(c, cfg.OverloadA, red, grey)], cx, cy, R, A0, Ang(c, cFull) - A0);
                if (t != ViewState.Unknown) Arc(g, _p.Inner[(int)ToneOf(t, cfg.OverheatC, red, grey)], cx, cy, R - 7, A0, Ang(t, tFull) - A0);

                Tick(g, _p.Limit, cx, cy, Ang((float)cfg.OverloadA, cFull), R - 9, R + 4);
                if (v.Peak[i] != ViewState.Unknown) Tick(g, red ? _p.PeakOnRed : _p.Peak, cx, cy, Ang(v.Peak[i], cFull), R - 2.5f, R + 2.5f);

                Brush valueBrush = grey ? _p.T3 : red ? _p.White : _p.T1;
                Brush tempBrush = grey ? _p.T3 : red ? _p.PinkText : t != ViewState.Unknown && t >= cfg.OverheatC * CautionFraction ? _p.ToneBrush[(int)ToneOf(t, cfg.OverheatC, false, false)] : _p.T2;
                var valueFont = c != ViewState.Unknown && c >= 100 ? _p.Value3 : _p.Value;
                g.DrawString(NumberText.Of(c), valueFont, valueBrush, new RectangleF(cx - 32, cy - 22, 64, 40), _p.Center);
                g.DrawString(NumberText.Deg(t), _p.Temp, tempBrush, new RectangleF(cx - 30, cy + R - 16, 60, 24), _p.Center);
                if (_l.Coax)
                {
                    float d = i < 4 ? -2.5f : 2.5f;   // up = top motor, down = bottom motor
                    _mark[0] = new PointF(cx, cy - 18.5f + d); _mark[1] = new PointF(cx - 4, cy - 18.5f - d); _mark[2] = new PointF(cx + 4, cy - 18.5f - d);
                    g.FillPolygon(grey ? _p.T3 : red ? _p.PinkText : _p.T2, _mark);
                }
            }
            g.Restore(saved);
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

        public void Dispose()
        {
            foreach (var b in _ringGlow) b.Dispose();
            _body.Dispose();
        }
    }
}
