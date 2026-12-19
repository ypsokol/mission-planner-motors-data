using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using MotorGuard.Core;

namespace MotorGuard.Plugin
{
    /// <summary>Monotonic seconds since the plugin loaded. Environment.TickCount wraps negative after 24.9 days of PC uptime.</summary>
    internal static class Clock
    {
        private static readonly System.Diagnostics.Stopwatch Watch = System.Diagnostics.Stopwatch.StartNew();
        public static double Seconds { get { return Watch.ElapsedTicks / (double)System.Diagnostics.Stopwatch.Frequency; } }
    }

    /// <summary>
    /// The plugin's own borderless tool window (the interface). It never takes focus from Mission Planner.
    /// Data arrives from Plugin.Loop (Mission Planner's plugin thread) through PostData; painting is on the UI thread.
    /// When the background is faded or off, this window is see-through (TransparencyKey) and a Backdrop window
    /// with its own Opacity sits under it. Every entry point is guarded: nothing here can throw into Mission Planner.
    /// </summary>
    internal sealed class MotorWindow : Form
    {
        private const int WS_EX_TOOLWINDOW = 0x80;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int WM_MOUSEACTIVATE = 0x21;
        private const int MA_NOACTIVATE = 3;
        private const int MaxPaintFaults = 20;

        private readonly Config _cfg;
        private readonly string _settingsPath;
        private readonly FaultGuard _guard;
        private readonly ILogSink _log;
        private readonly Renderer _renderer = new Renderer();
        private readonly object _sync = new object();
        private readonly ViewState _pending = new ViewState();   // written by the data thread under _sync
        private readonly ViewState _paint = new ViewState();     // UI thread only
        private readonly ViewState _posted = new ViewState();    // last state handed to the UI thread (data thread, under _sync)
        private readonly MethodInvoker _refresh;
        private int _refreshQueued;
        private volatile bool _visible;

        private readonly ContextMenuStrip _menu = new ContextMenuStrip();
        private readonly ToolStripMenuItem _miRings, _miTapes, _miBg, _miTransparent, _miPin, _miSize, _miClose;
        private readonly ToolStripMenuItem[] _miScales = new ToolStripMenuItem[4];
        private readonly ToolStripMenuItem[] _miBgLevels = new ToolStripMenuItem[5];
        private readonly Backdrop _backdrop;

        private float _scale = 1f;
        private HeaderButton _hover = HeaderButton.None, _pressed = HeaderButton.None;
        private bool _dragging;
        private Point _dragOffset;
        private bool _paintBroken;

        public MotorWindow(Config cfg, string settingsPath, FaultGuard guard, ILogSink log)
        {
            _cfg = cfg;
            _settingsPath = settingsPath;
            _guard = guard;
            _log = log;
            _refresh = OnRefresh;

            Text = Edition.WindowTitle;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Renderer.Background;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            TopMost = _cfg.Pinned;

            // Named handlers so Dispose can unsubscribe them: Mono's ToolStripManager keeps menus alive,
            // and a live handler would keep this whole window alive with it.
            _miRings = new ToolStripMenuItem("Rings");
            _miTapes = new ToolStripMenuItem("Tapes");
            _miBg = new ToolStripMenuItem("Background");
            _miTransparent = new ToolStripMenuItem("Transparent design");
            _miTransparent.Click += OnMenuItem;
            for (int i = 0; i < Config.AllowedBgOpacity.Length; i++)
            {
                _miBgLevels[i] = new ToolStripMenuItem(Config.AllowedBgOpacity[i] + "%" + (i == 0 ? " (solid)" : ""));
                _miBgLevels[i].Click += OnMenuItem;
                _miBg.DropDownItems.Add(_miBgLevels[i]);
            }
            _miPin = new ToolStripMenuItem("Pin on top");
            _miSize = new ToolStripMenuItem("Size");
            _miClose = new ToolStripMenuItem("Close");
            _miRings.Click += OnMenuItem; _miTapes.Click += OnMenuItem; _miPin.Click += OnMenuItem; _miClose.Click += OnMenuItem;
            for (int i = 0; i < Config.AllowedScales.Length; i++)
            {
                _miScales[i] = new ToolStripMenuItem(Config.AllowedScales[i] + "%") { Tag = Config.AllowedScales[i] };
                _miScales[i].Click += OnMenuItem;
                _miSize.DropDownItems.Add(_miScales[i]);
            }
            _menu.Items.AddRange(new ToolStripItem[] { _miRings, _miTapes, new ToolStripSeparator(), _miBg, _miTransparent, new ToolStripSeparator(), _miPin, _miSize, new ToolStripSeparator(), _miClose });
            ContextMenuStrip = _menu;   // right click; the ••• button opens the same menu

            _backdrop = new Backdrop(this, _guard) { TopMost = _cfg.Pinned, ContextMenuStrip = _menu };
            Owner = _backdrop;          // owned window: the interface always stays above its backdrop

            ApplyScale();
            ApplyLook();
            UpdateMenuChecks();
        }

        // ---------------- window behaviour ----------------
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
            catch (Exception ex) { _guard.Report(Sites.Window, "wndproc", ex); }
            base.WndProc(ref m);
        }

        public bool IsShown { get { return _visible; } }
        public float CurrentScale { get { return _scale; } }

        protected override void OnVisibleChanged(EventArgs e)
        {
            try { _visible = Visible; base.OnVisibleChanged(e); SyncBackdrop(); }
            catch (Exception ex) { _guard.Report(Sites.Window, "visible", ex); }
        }

        // The backdrop follows the interface window (our own override, not an event subscription).
        protected override void OnLocationChanged(EventArgs e)
        {
            try { base.OnLocationChanged(e); if (_backdrop != null && _backdrop.Visible) _backdrop.Location = Location; }
            catch (Exception ex) { _guard.Report(Sites.Window, "location", ex); }
        }

        /// <summary>Shows, hides, places and fades the backdrop to match the interface window and settings.</summary>
        private void SyncBackdrop()
        {
            if (_backdrop == null || _backdrop.IsDisposed) return;
            bool need = Visible && !_cfg.Transparent && _cfg.BgOpacity < 100;
            if (!need)
            {
                if (_backdrop.Visible) _backdrop.Hide();
                return;
            }
            _backdrop.Bounds = Bounds;
            _backdrop.TopMost = _cfg.Pinned;
            double op = _cfg.BgOpacity / 100.0;
            if (Math.Abs(_backdrop.Opacity - op) > 0.001) _backdrop.Opacity = op;
            if (!_backdrop.Visible) _backdrop.Show();
        }

        /// <summary>Solid: one opaque window. Faded or transparent: see-through interface (+ backdrop when faded).</summary>
        private void ApplyLook()
        {
            bool see = _cfg.SeeThrough;
            try
            {
                BackColor = see ? Renderer.Key : Renderer.Background;
                TransparencyKey = see ? Renderer.Key : Color.Empty;
            }
            catch (Exception ex) { _guard.Report(Sites.Window, "transparency", ex); }
            SyncBackdrop();
            Invalidate();
        }

        internal Backdrop BackdropForTest { get { return _backdrop; } }

        /// <summary>Shows the window without taking focus; places it near the cursor the first time.</summary>
        public void ShowNear(Point cursor)
        {
            if (!Visible)
            {
                Location = PickLocation(cursor);
                Show();
            }
            if (!_cfg.Visible) { _cfg.Visible = true; Save(); }   // remembered: reopens with Mission Planner
            Invalidate();
        }

        private Point PickLocation(Point cursor)
        {
            var size = Size;
            Point p = _cfg.WindowX != Config.NoPosition ? new Point(_cfg.WindowX, _cfg.WindowY) : new Point(cursor.X + 12, cursor.Y + 12);
            Rectangle area;
            try { area = Screen.FromPoint(new Point(p.X + size.Width / 2, p.Y + size.Height / 2)).WorkingArea; }
            catch { area = new Rectangle(0, 0, 1024, 768); }
            if (!area.IntersectsWith(new Rectangle(p, size))) p = new Point(cursor.X + 12, cursor.Y + 12);
            int x = Math.Max(area.Left, Math.Min(p.X, area.Right - size.Width));
            int y = Math.Max(area.Top, Math.Min(p.Y, area.Bottom - size.Height));
            return new Point(x, y);
        }

        private void ApplyScale()
        {
            float dpi = ReadDpi();
            _scale = _cfg.ScalePercent / 100f * dpi / 96f;
            ClientSize = new Size((int)Math.Ceiling(Renderer.W * _scale), (int)Math.Ceiling(Renderer.H * _scale));
            var old = Region;
            using (var shape = Renderer.WindowShape(_scale)) Region = new Region(shape);
            old?.Dispose();
            if (_backdrop != null && !_backdrop.IsDisposed)
            {
                _backdrop.ClientSize = ClientSize;
                var oldB = _backdrop.Region;
                using (var shape = Renderer.WindowShape(_scale)) _backdrop.Region = new Region(shape);
                oldB?.Dispose();
                SyncBackdrop();
            }
            Invalidate();
        }

        // Graphics.DpiX exists on every runtime (Control.DeviceDpi does not exist on older ones).
        private float ReadDpi()
        {
            try
            {
                using (var g = CreateGraphics())
                {
                    float d = g.DpiX;
                    return d >= 48 && d <= 480 ? d : 96f;
                }
            }
            catch (Exception ex)
            {
                _guard.Report(Sites.Window, "dpi", ex);
                return 96f;
            }
        }

        // ---------------- data (called from the plugin thread) ----------------
        /// <summary>Called by Plugin.Loop on Mission Planner's plugin thread. Never throws.</summary>
        public void PostData(MpReader reader, MotorEngine engine, bool fault)
        {
            if (!_visible || IsDisposed) return;
            lock (_sync)
            {
                if (!fault)
                {
                    reader.Read(engine, Clock.Seconds);
                    engine.Update();
                }
                _pending.From(engine, fault);
                if (!_pending.DataDiffers(_posted)) return;   // nothing visible changed: no UI work, no allocation
                _posted.CopyFrom(_pending);
            }
            if (Interlocked.Exchange(ref _refreshQueued, 1) == 0)
            {
                try { BeginInvoke(_refresh); }
                catch (Exception) { Interlocked.Exchange(ref _refreshQueued, 0); } // handle gone during close
            }
        }

        private void OnRefresh()
        {
            try
            {
                Interlocked.Exchange(ref _refreshQueued, 0);
                bool differs;
                lock (_sync) differs = _pending.DataDiffers(_paint);
                if (differs) Invalidate();
            }
            catch (Exception ex) { _guard.Report(Sites.Tick, "refresh", ex); }
        }

        // ---------------- painting ----------------
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // everything is painted in OnPaint
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            try
            {
                lock (_sync) _paint.CopyFrom(_pending);
                _paint.Pinned = _cfg.Pinned; _paint.Hover = _hover; _paint.Pressed = _pressed;
                if (_paintBroken) { e.Graphics.Clear(BackColor); return; }
                _renderer.Paint(e.Graphics, _scale, _cfg.Design, _paint, _cfg);
                _guard.Ok(Sites.Paint);
            }
            catch (Exception ex)
            {
                if (_guard.Report(Sites.Paint, "paint", ex) >= MaxPaintFaults) _paintBroken = true;
                try { e.Graphics.Clear(BackColor); } catch { }
            }
        }

        /// <summary>Test hook: sets the displayed state directly from an engine.</summary>
        internal void InjectState(MotorEngine engine, bool fault)
        {
            lock (_sync) _pending.From(engine, fault);
        }

        internal HeaderButton HoverForTest { set { _hover = value; } }

        /// <summary>Renders the current state into a bitmap (used by tests and previews).</summary>
        public void RenderTo(Graphics g)
        {
            lock (_sync) _paint.CopyFrom(_pending);
            _paint.Pinned = _cfg.Pinned; _paint.Hover = _hover; _paint.Pressed = _pressed;
            _renderer.Paint(g, _scale, _cfg.Design, _paint, _cfg);
        }

        // ---------------- mouse ----------------
        private HeaderButton HitAt(Point client) { return Renderer.HitTest(client.X / _scale, client.Y / _scale); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            try { base.OnMouseDown(e); HandleMouseDown(e); }
            catch (Exception ex) { _guard.Report(Sites.Mouse, "down", ex); }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            try { base.OnMouseMove(e); HandleMouseMove(e); }
            catch (Exception ex) { _guard.Report(Sites.Mouse, "move", ex); }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            try { base.OnMouseUp(e); HandleMouseUp(e); }
            catch (Exception ex) { _guard.Report(Sites.Mouse, "up", ex); }
        }

        internal void HandleMouseDown(MouseEventArgs e)
        {
            {
                if (e.Button != MouseButtons.Left) return;
                var hit = HitAt(e.Location);
                if (hit != HeaderButton.None) { _pressed = hit; Invalidate(); return; }
                _dragging = true;
                _dragOffset = new Point(Cursor.Position.X - Left, Cursor.Position.Y - Top);
                Capture = true;
            }
        }

        internal void HandleMouseMove(MouseEventArgs e)
        {
            {
                if (_dragging)
                {
                    var c = Cursor.Position;
                    Location = new Point(c.X - _dragOffset.X, c.Y - _dragOffset.Y);
                    return;
                }
                var hit = HitAt(e.Location);
                if (hit != _hover) { _hover = hit; Invalidate(); }
            }
        }

        internal void HandleMouseUp(MouseEventArgs e)
        {
            {
                if (e.Button != MouseButtons.Left) return;
                if (_dragging)
                {
                    _dragging = false;
                    Capture = false;
                    _cfg.WindowX = Left; _cfg.WindowY = Top;
                    Save();
                    return;
                }
                var hit = HitAt(e.Location);
                var pressed = _pressed;
                _pressed = HeaderButton.None;
                Invalidate();
                if (hit == pressed && hit != HeaderButton.None) PressButton(hit);
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            try
            {
                base.OnMouseLeave(e);
                if (_hover != HeaderButton.None) { _hover = HeaderButton.None; Invalidate(); }
            }
            catch (Exception ex) { _guard.Report(Sites.Mouse, "leave", ex); }
        }

        /// <summary>Header button action (also used by tests).</summary>
        public void PressButton(HeaderButton b)
        {
            switch (b)
            {
                case HeaderButton.Close: CloseWindow(); break;
                case HeaderButton.Pin: TogglePin(); break;
                case HeaderButton.Menu:
                    UpdateMenuChecks();
                    _menu.Show(this, new Point((int)((Renderer.ButtonX(HeaderButton.Menu) - 9) * _scale), (int)(Renderer.Hdr * _scale)));
                    break;
            }
        }

        // ---------------- actions ----------------
        public void SetDesign(DesignKind d)
        {
            if (_cfg.Design == d) return;
            _cfg.Design = d;
            UpdateMenuChecks();
            Save();
            Invalidate();
        }

        /// <summary>Background plate opacity (interface stays 100 %). Picking a level leaves the transparent design.</summary>
        public void SetBgOpacity(int percent)
        {
            if (Array.IndexOf(Config.AllowedBgOpacity, percent) < 0) return;
            if (_cfg.BgOpacity == percent && !_cfg.Transparent) return;
            _cfg.BgOpacity = percent;
            _cfg.Transparent = false;
            ApplyLook();
            UpdateMenuChecks();
            Save();
        }

        /// <summary>Transparent design on/off: no background at all, buttons on their own plates.</summary>
        public void ToggleTransparent()
        {
            _cfg.Transparent = !_cfg.Transparent;
            ApplyLook();
            UpdateMenuChecks();
            Save();
        }

        public void TogglePin()
        {
            _cfg.Pinned = !_cfg.Pinned;
            TopMost = _cfg.Pinned;
            SyncBackdrop();
            UpdateMenuChecks();
            Save();
            Invalidate();
        }

        public void SetScale(int percent)
        {
            if (Array.IndexOf(Config.AllowedScales, percent) < 0 || percent == _cfg.ScalePercent) return;
            _cfg.ScalePercent = percent;
            ApplyScale();
            UpdateMenuChecks();
            Save();
        }

        /// <summary>Pilot closes the window (button or menu): it stays closed next time Mission Planner starts.</summary>
        public void CloseWindow()
        {
            if (_dragging) { _dragging = false; Capture = false; }
            if (Visible) { _cfg.WindowX = Left; _cfg.WindowY = Top; }
            _cfg.Visible = false;
            Save();
            Hide();
        }

        /// <summary>Mission Planner is closing: remember whether the window was open, then hide.</summary>
        public void Shutdown()
        {
            if (_dragging) { _dragging = false; Capture = false; }
            _cfg.Visible = Visible;
            if (Visible) { _cfg.WindowX = Left; _cfg.WindowY = Top; }
            Save();
            Hide();
        }

        public ContextMenuStrip WindowMenu { get { return _menu; } }

        private void UpdateMenuChecks()
        {
            _miRings.Checked = _cfg.Design == DesignKind.Rings;
            _miTapes.Checked = _cfg.Design == DesignKind.Tapes;
            _miPin.Checked = _cfg.Pinned;
            _miTransparent.Checked = _cfg.Transparent;
            for (int i = 0; i < _miBgLevels.Length; i++) _miBgLevels[i].Checked = !_cfg.Transparent && Config.AllowedBgOpacity[i] == _cfg.BgOpacity;
            for (int i = 0; i < _miScales.Length; i++) _miScales[i].Checked = Config.AllowedScales[i] == _cfg.ScalePercent;
        }

        private void Save()
        {
            if (!SettingsStore.Save(_settingsPath, _cfg, _log)) _guard.Report(Sites.Settings, "save", null);
        }

        private void OnMenuItem(object sender, EventArgs e)
        {
            try
            {
                if (sender == _miRings) SetDesign(DesignKind.Rings);
                else if (sender == _miTapes) SetDesign(DesignKind.Tapes);
                else if (sender == _miPin) TogglePin();
                else if (sender == _miClose) CloseWindow();
                else if (sender == _miTransparent) ToggleTransparent();
                else if (Array.IndexOf(_miBgLevels, sender) >= 0) SetBgOpacity(Config.AllowedBgOpacity[Array.IndexOf(_miBgLevels, sender)]);
                else if ((sender as ToolStripItem)?.Tag is int pct) SetScale(pct);
            }
            catch (Exception ex) { _guard.Report(Sites.Menu, "menu", ex); }
        }

        protected override void Dispose(bool disposing)
        {
            try
            {
                if (disposing)
                {
                    _visible = false;
                    // Break every path from static WinForms tables (ToolStripManager) back to this window.
                    ContextMenuStrip = null;
                    _miRings.Click -= OnMenuItem; _miTapes.Click -= OnMenuItem; _miPin.Click -= OnMenuItem; _miClose.Click -= OnMenuItem;
                    _miTransparent.Click -= OnMenuItem;
                    foreach (var item in _miBgLevels) { item.Click -= OnMenuItem; item.Dispose(); }
                    _miBg.DropDownItems.Clear();
                    if (_backdrop != null)
                    {
                        Owner = null;
                        _backdrop.ContextMenuStrip = null;
                        var oldB = _backdrop.Region;
                        _backdrop.Dispose();
                        oldB?.Dispose();
                    }
                    foreach (var item in _miScales) { item.Click -= OnMenuItem; item.Dispose(); }
                    _miSize.DropDownItems.Clear();
                    var items = new ToolStripItem[_menu.Items.Count];
                    _menu.Items.CopyTo(items, 0);
                    _menu.Items.Clear();
                    foreach (var item in items) item.Dispose();
                    _menu.Dispose();
                    _renderer.Dispose();
                    Region?.Dispose();
                }
                base.Dispose(disposing);
            }
            catch (Exception ex) { _guard.Report(Sites.Window, "dispose", ex); }
        }
    }
}
