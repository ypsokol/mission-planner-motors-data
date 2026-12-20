using System;
using System.Drawing;
using System.Windows.Forms;
using MotorGuard.Core;

namespace MotorGuard.Plugin
{
    /// <summary>
    /// The faded background plate behind the interface window. A plain borderless tool window with Form.Opacity,
    /// same bounds and rounded region as the interface, which it owns (so the interface always stays above it).
    /// It never takes focus and only forwards the mouse to the interface window (drag, right-click menu).
    /// Painted only when shown or resized, never per telemetry update.
    /// </summary>
    internal sealed class Backdrop : NoActivateWindow
    {
        private readonly MotorWindow _front;

        public Backdrop(MotorWindow front, FaultGuard guard) : base(guard, "backdrop ")
        {
            _front = front;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            try { e.Graphics.Clear(BackColor); }
            catch (Exception ex) { Guard.Report(Sites.Paint, "backdrop paint", ex); }
        }

        // Same bounds as the interface window, so client coordinates are identical: forward as-is.
        internal override void HandleMouseDown(MouseEventArgs e) { _front.HandleMouseDown(e); }
        internal override void HandleMouseMove(MouseEventArgs e) { _front.HandleMouseMove(e); }
        internal override void HandleMouseUp(MouseEventArgs e) { _front.HandleMouseUp(e); }
    }
}
