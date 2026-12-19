using System;
using System.Windows.Forms;
using MotorGuard.Core;

namespace MotorGuard.Plugin
{
    /// <summary>
    /// A borderless tool window that never takes focus from Mission Planner, with every mouse and message entry
    /// point guarded. Shared by the interface window and its backdrop so the two cannot drift apart.
    /// Subclasses do the work in HandleMouseDown/Move/Up and paint in OnPaint.
    /// </summary>
    internal abstract class NoActivateWindow : Form
    {
        private const int WS_EX_TOOLWINDOW = 0x80;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int WM_MOUSEACTIVATE = 0x21;
        private const int MA_NOACTIVATE = 3;

        protected readonly FaultGuard Guard;
        // Fault-site names are built once here; the log tells the two windows apart by the prefix.
        private readonly string _wndProcName, _downName, _moveName, _upName;

        /// <param name="logPrefix">"" for the interface window, "backdrop " for the backdrop.</param>
        protected NoActivateWindow(FaultGuard guard, string logPrefix)
        {
            Guard = guard;
            _wndProcName = logPrefix + "wndproc";
            _downName = logPrefix + "down";
            _moveName = logPrefix + "move";
            _upName = logPrefix + "up";
            Text = Edition.WindowTitle;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Renderer.Background;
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
            catch (Exception ex) { Guard.Report(Sites.Window, _wndProcName, ex); }
            base.WndProc(ref m);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // everything is painted in OnPaint
        }

        // internal, so the backdrop can forward to the interface window's handlers
        internal abstract void HandleMouseDown(MouseEventArgs e);
        internal abstract void HandleMouseMove(MouseEventArgs e);
        internal abstract void HandleMouseUp(MouseEventArgs e);

        protected override void OnMouseDown(MouseEventArgs e)
        {
            try { base.OnMouseDown(e); HandleMouseDown(e); }
            catch (Exception ex) { Guard.Report(Sites.Mouse, _downName, ex); }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            try { base.OnMouseMove(e); HandleMouseMove(e); }
            catch (Exception ex) { Guard.Report(Sites.Mouse, _moveName, ex); }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            try { base.OnMouseUp(e); HandleMouseUp(e); }
            catch (Exception ex) { Guard.Report(Sites.Mouse, _upName, ex); }
        }
    }
}
