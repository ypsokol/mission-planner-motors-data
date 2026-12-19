using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using MotorGuard.Core;
using static MotorGuard.Plugin.Renderer;

namespace MotorGuard.Plugin
{
    /// <summary>The Tapes design: four vertical load/temperature tapes. Moved out of Renderer unchanged.</summary>
    internal sealed class TapesPainter : IDisposable
    {
        private static readonly string[] Labels = { "M1", "M2", "M3", "M4" };
        private static readonly int[] TapeOrder = { 2, 0, 1, 3 }; // left to right: M3 M1 M2 M4 (front pair first)
        private const float TapeTop = Hdr + 22, TapeBot = Hdr + 116;

        private readonly Paints _p;
        private readonly Brush[] _tapeGlow = new Brush[4];
        private readonly GraphicsPath[] _tapeGlowPath = new GraphicsPath[4];
        private readonly PointF[] _tri = new PointF[3];

        public TapesPainter(Paints palette)
        {
            _p = palette;
            for (int i = 0; i < 4; i++)
            {
                float x = 10 + i * 52 - 3;
                _tapeGlowPath[i] = RoundRect(x, Hdr + 4, 50, 161, 7);
                _tapeGlow[i] = new LinearGradientBrush(new PointF(0, Hdr + 4), new PointF(0, Hdr + 165), _p.Theme.AlarmGlowTop, _p.Theme.AlarmGlowTapeBottom);
            }
        }

        // ---------------- tapes ----------------
        private static float TapeY(float v, float full)
        {
            if (v < 0) v = 0;
            if (v > full) v = full;
            return TapeBot - (TapeBot - TapeTop) * v / full;
        }

        public void Paint(Graphics g, ViewState v, Config cfg, bool seeThrough)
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
                    g.DrawPath(_p.Rim, _tapeGlowPath[col]);
                }
                if (seeThrough && !red)
                {
                    // over the map: label on its own plate, brighter text
                    g.FillRectangle(_p.Plate, x + 9, Hdr + 7, 26, 12);
                    g.DrawRectangle(_p.PlateRim, x + 9, Hdr + 7, 26, 12);
                }
                g.DrawString(Labels[i], _p.Label, red ? _p.PinkLabel : seeThrough ? _p.T1 : _p.T2, new RectangleF(x - 2, Hdr + 5, 48, 16), _p.Center);
                if (!red)
                {
                    g.FillRectangle(_p.OkZone, x, yCau, 2, TapeBot - yCau);
                    g.FillRectangle(_p.AmberZone, x, yLim, 2, yCau - yLim);
                    g.FillRectangle(_p.RedZone, x, TapeTop, 2, yLim - TapeTop);
                }
                var track = red ? (Brush)_p.OnRedTrack : _p.Surf;
                g.FillRectangle(track, x + 6, TapeTop, 16, TapeBot - TapeTop);
                g.FillRectangle(track, x + 25, TapeTop, 10, TapeBot - TapeTop);

                int c = v.Curr[i], t = v.Temp[i];
                if (c != ViewState.Unknown)
                {
                    float y = TapeY(c, cFull);
                    g.FillRectangle(_p.ToneBrush[(int)ToneOf(c, cfg.OverloadA, red, grey)], x + 6, y, 16, TapeBot - y);
                }
                if (t != ViewState.Unknown)
                {
                    float y = TapeY(t, tFull);
                    g.FillRectangle(_p.ToneBrush[(int)ToneOf(t, cfg.OverheatC, red, grey)], x + 25, y, 10, TapeBot - y);
                }
                if (v.Peak[i] != ViewState.Unknown)
                {
                    float py = TapeY(v.Peak[i], cFull);
                    _tri[0] = new PointF(x + 22, py); _tri[1] = new PointF(x + 25.5f, py - 2.5f); _tri[2] = new PointF(x + 25.5f, py + 2.5f);
                    g.FillPolygon(red ? _p.White : _p.T2, _tri);
                }
                g.DrawLine(_p.Limit, x - 1, yLim, x + 38, yLim);

                Box(g, x, TapeBot + 6, c, cfg.OverloadA, red, grey, false, seeThrough);
                Box(g, x, TapeBot + 25, t, cfg.OverheatC, red, grey, true, seeThrough);
            }
        }

        private void Box(Graphics g, float x, float y, int value, double limit, bool red, bool grey, bool isTemp, bool seeThrough)
        {
            Brush text;
            if (red)
            {
                g.FillRectangle(_p.BoxOnRed, x, y, 44, 16);
                text = grey ? _p.T3 : value != ViewState.Unknown && value > limit ? _p.White : _p.PinkText;
            }
            else
            {
                bool caution = !grey && value != ViewState.Unknown && value >= limit * CautionFraction;
                if (seeThrough) g.FillRectangle(_p.Plate, x, y, 44, 16);   // solid readout over the map
                g.DrawRectangle(caution ? _p.BoxAmber : seeThrough ? _p.PlateRim : _p.BoxHair, x + 0.5f, y + 0.5f, 43, 15);
                text = grey ? _p.T3 : caution ? _p.ToneBrush[(int)Tone.Amber] : _p.T1;
            }
            g.DrawString(NumberText.Of(value), isTemp ? _p.TapeTemp : _p.TapeValue, text, new RectangleF(x, y - 2, 31, 20), _p.Right);
            g.DrawString(isTemp ? "°" : "A", _p.Unit, red ? _p.PinkLabel : _p.T3, new RectangleF(x + 32, y - 1, 10, 20), _p.Left);
        }
        public void Dispose()
        {
            foreach (var b in _tapeGlow) b.Dispose();
            foreach (var p in _tapeGlowPath) p.Dispose();
        }
    }
}
