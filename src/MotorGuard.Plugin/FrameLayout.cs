using System;
using MotorGuard.Core;

namespace MotorGuard.Plugin
{
    /// <summary>Where each motor's ring sits (offsets from the frame centre, x right, y down, full-size units).
    /// Scale, centre and window height follow from the offsets, so a new frame type is one more row.</summary>
    internal sealed class FrameLayout
    {
        private const float RingEdge = 37.5f;   // ring radius with its red glow
        public readonly float[] X, Y;
        public readonly bool Coax;              // motors 1-4 on top, 5-8 below them on the same arms
        public readonly float Scale, CentreY, Height;

        public FrameLayout(float[] x, float[] y, bool coax = false)
        {
            X = x; Y = y; Coax = coax;
            float mx = 0, my = 0;
            foreach (float v in x) mx = Math.Max(mx, Math.Abs(v));
            foreach (float v in y) my = Math.Max(my, Math.Abs(v));
            Scale = Math.Min(1f, (Renderer.W - 10) / (2 * (mx + RingEdge)));
            float half = (my + RingEdge) * Scale;
            CentreY = Renderer.Hdr + 5.5f + half;
            Height = (float)Math.Ceiling(CentreY + half + 7.5f + Renderer.Hdr);
        }

        /// <summary>Motors on a circle; angles in degrees clockwise from the nose, M1 first (as in ArduPilot's AP_MotorsMatrix).</summary>
        public static FrameLayout Circle(float r, params double[] deg)
        {
            var x = new float[deg.Length]; var y = new float[deg.Length];
            for (int i = 0; i < deg.Length; i++)
            {
                x[i] = (float)(r * Math.Sin(deg[i] * Math.PI / 180));
                y[i] = (float)(-r * Math.Cos(deg[i] * Math.PI / 180));
            }
            return new FrameLayout(x, y);
        }

        private static readonly FrameLayout Quad = new FrameLayout(new float[] { 56, -56, -56, 56 }, new float[] { -41, 41, -41, 41 });
        /// <summary>Index = FrameKind (Auto is never drawn; it is resolved to a frame first).</summary>
        public static readonly FrameLayout[] All =
        {
            Quad, Quad,
            Circle(80, 90, -90, -30, 150, 30, -150),
            Circle(104.5f, 22.5, -157.5, 67.5, 157.5, -22.5, -112.5, -67.5, 112.5),
            new FrameLayout(new float[] { 116, -116, -116, 116, -40, 40, 40, -40 }, new float[] { -41, -41, 41, 41, -41, -41, 41, 41 }, true)
        };
    }
}
