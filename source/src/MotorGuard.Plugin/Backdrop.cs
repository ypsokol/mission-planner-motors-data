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
    internal sealed class Backdrop : Form
    {
        private const int WS_EX_TOOLWINDOW = 0x80;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int WM_MOUSEACTIVATE = 0x21;
        private const int MA_NOACTIVATE = 3;

        private readonly MotorWindow _front;
        private readonly FaultGuard _guard;

        public Backdrop(MotorWindow front, FaultGuard guard)
        {
            _front = front;
            _guard = guard;
            Text = Edition.WindowTitle;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Renderer.Background;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            try
            {
                if (m.Msg == WM_MOUSEACTIVATE) { m.Result = (IntPtr)MA_NOACTIVATE; return; }
            }
            catch (Exception ex) { _guard.Report(Sites.Window, "backdrop wndproc", ex); }
            base.WndProc(ref m);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // everything is painted in OnPaint
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            try { e.Graphics.Clear(BackColor); }
            catch (Exception ex) { _guard.Report(Sites.Paint, "backdrop paint", ex); }
        }

        // Same bounds as the interface window, so client coordinates are identical: forward as-is.
        protected override void OnMouseDown(MouseEventArgs e)
        {
            try { base.OnMouseDown(e); _front.HandleMouseDown(e); }
            catch (Exception ex) { _guard.Report(Sites.Mouse, "backdrop down", ex); }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            try { base.OnMouseMove(e); _front.HandleMouseMove(e); }
            catch (Exception ex) { _guard.Report(Sites.Mouse, "backdrop move", ex); }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            try { base.OnMouseUp(e); _front.HandleMouseUp(e); }
            catch (Exception ex) { _guard.Report(Sites.Mouse, "backdrop up", ex); }
        }
    }
}
