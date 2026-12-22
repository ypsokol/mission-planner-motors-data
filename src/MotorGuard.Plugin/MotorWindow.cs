using System;
using System.Drawing;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Forms;
using MotorGuard.Core;

namespace MotorGuard.Plugin
{
    /// <summary>
    /// The plugin's own borderless tool window (the interface). It never takes focus from Mission Planner.
    /// Data arrives from Plugin.Loop (Mission Planner's plugin thread) through PostData; painting is on the UI thread.
    /// When the background is faded or off, this window is see-through (TransparencyKey) and a Backdrop window
    /// with its own Opacity sits under it. Every entry point is guarded: nothing here can throw into Mission Planner.
    /// </summary>
    internal sealed class MotorWindow : NoActivateWindow
    {
        private readonly Config _cfg;
        private readonly string _settingsPath;
        private readonly ILogSink _log;
        private readonly Renderer _renderer;
        private readonly object _sync = new object();
        private readonly ViewState _pending = new ViewState();   // written by the data thread under _sync
        private readonly ViewState _paint = new ViewState();     // UI thread only
        private readonly ViewState _posted = new ViewState();    // last state handed to the UI thread (data thread, under _sync)
        private readonly MethodInvoker _refresh;
        private int _refreshQueued;
        private volatile bool _visible;

        private readonly ContextMenuStrip _menu = new ContextMenuStrip();
        private readonly List<ToolStripMenuItem> _handled = new List<ToolStripMenuItem>();   // items with our click handler
        private readonly ToolStripMenuItem _miRings, _miTapes, _miMotors, _miCopter, _miEditProfile, _miNewProfile, _miTheme, _miBg, _miTransparent, _miRounded, _miPin, _miSize, _miClose;
        private readonly ToolStripMenuItem[] _miThemes = new ToolStripMenuItem[Palettes.All.Length];
        private readonly ToolStripMenuItem[] _miFrames = new ToolStripMenuItem[Frames.Names.Length];   // index = FrameKind
        // One item per possible profile, shown or hidden: items made anew for each change would leak on Mono.
        private readonly ToolStripMenuItem[] _miProfiles = new ToolStripMenuItem[CopterProfile.MaxCount];
        private readonly ToolStripSeparator _profileLine = new ToolStripSeparator();
        private ProfileWindow _profile;
        private Config _forEngine;   // a finished copy of the settings for the data thread; null once it was taken
        private readonly ToolStripMenuItem[] _miScales = new ToolStripMenuItem[Config.AllowedScales.Length];
        private readonly ToolStripMenuItem[] _miBgLevels = new ToolStripMenuItem[5];
        private readonly Backdrop _backdrop;

        private float _scale = 1f;
        private FrameKind _frame = FrameKind.QuadX;   // frame the window is sized for (UI thread)
        private HeaderButton _hover = HeaderButton.None, _pressed = HeaderButton.None;
        private bool _dragging;
        private Point _dragOffset;

        public MotorWindow(Config cfg, string settingsPath, FaultGuard guard, ILogSink log) : base(guard, "")
        {
            _cfg = cfg;
            _settingsPath = settingsPath;
            _log = log;
            _forEngine = cfg.Clone();
            _refresh = OnRefresh;
            _renderer = new Renderer(Palettes.Find(_cfg.Theme));   // saved theme, before the first paint

            if (_cfg.Frame != FrameKind.Auto) _frame = _pending.Frame = _cfg.Frame;   // right size from the start

            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            TopMost = _cfg.Pinned;

            // Every clickable item goes through Item(), so Dispose can unsubscribe them all (Mono's ToolStripManager
            // keeps menus alive, and a live handler would keep this whole window alive with it).
            _miRings = Item("Rings");
            _miTapes = Item("Tapes");
            _miMotors = new ToolStripMenuItem("Motors");
            for (int i = 0; i < _miFrames.Length; i++)
            {
                _miFrames[i] = Item(Frames.Names[i]);
                _miMotors.DropDownItems.Add(_miFrames[i]);
            }
            _miCopter = new ToolStripMenuItem("Copter");
            for (int i = 0; i < _miProfiles.Length; i++)
            {
                _miProfiles[i] = Item("");
                _miCopter.DropDownItems.Add(_miProfiles[i]);
            }
            _miEditProfile = Item("Edit…");
            _miNewProfile = Item("New…");
            _miCopter.DropDownItems.AddRange(new ToolStripItem[] { _profileLine, _miEditProfile, _miNewProfile });
            _miTheme = new ToolStripMenuItem("Theme");
            for (int i = 0; i < Palettes.All.Length; i++)
            {
                _miThemes[i] = Item(Palettes.All[i].Name);
                _miTheme.DropDownItems.Add(_miThemes[i]);
            }
            _miBg = new ToolStripMenuItem("Background");
            _miTransparent = Item("Transparent design");
            _miRounded = Item("Rounded corners");
            for (int i = 0; i < Config.AllowedBgOpacity.Length; i++)
            {
                _miBgLevels[i] = Item(Config.AllowedBgOpacity[i] + "%" + (i == 0 ? " (solid)" : ""));
                _miBg.DropDownItems.Add(_miBgLevels[i]);
            }
            _miPin = Item("Pin on top");
            _miSize = new ToolStripMenuItem("Size");
            _miClose = Item("Close");
            for (int i = 0; i < Config.AllowedScales.Length; i++)
            {
                _miScales[i] = Item(Config.AllowedScales[i] + "%", Config.AllowedScales[i]);
                _miSize.DropDownItems.Add(_miScales[i]);
            }
            _menu.Items.AddRange(new ToolStripItem[] { _miRings, _miTapes, _miMotors, _miCopter, new ToolStripSeparator(), _miTheme, _miBg, _miTransparent, _miRounded, new ToolStripSeparator(), _miPin, _miSize, new ToolStripSeparator(), _miClose });
            ContextMenuStrip = _menu;   // right click; the ••• button opens the same menu

            _backdrop = new Backdrop(this, Guard) { TopMost = _cfg.Pinned, ContextMenuStrip = _menu };
            Owner = _backdrop;          // owned window: the interface always stays above its backdrop

            ApplyScale();
            ApplyLook();
            UpdateMenuChecks();
        }

        // ---------------- window behaviour ----------------
        public bool IsShown { get { return _visible; } }
        public float CurrentScale { get { return _scale; } }

        protected override void OnVisibleChanged(EventArgs e)
        {
            try { _visible = Visible; base.OnVisibleChanged(e); SyncBackdrop(); }
            catch (Exception ex) { Guard.Report(Sites.Window, "visible", ex); }
        }

        // The backdrop follows the interface window (our own override, not an event subscription).
        protected override void OnLocationChanged(EventArgs e)
        {
            try { base.OnLocationChanged(e); if (_backdrop != null && _backdrop.Visible) _backdrop.Location = Location; }
            catch (Exception ex) { Guard.Report(Sites.Window, "location", ex); }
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
            if (_backdrop.BackColor != _renderer.Theme.Background) _backdrop.BackColor = _renderer.Theme.Background;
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
                BackColor = see ? Renderer.Key : _renderer.Theme.Background;
                TransparencyKey = see ? Renderer.Key : Color.Empty;
            }
            catch (Exception ex) { Guard.Report(Sites.Window, "transparency", ex); }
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
            Point p = _cfg.WindowX != Config.NoPosition ? new Point(_cfg.WindowX, _cfg.WindowY) : new Point(cursor.X + 12, cursor.Y + 12);
            return OnScreen(p, new Point(cursor.X + 12, cursor.Y + 12));
        }

        /// <summary>Moves a window position fully onto its screen; fallback is used when it is on no screen at all.</summary>
        private Point OnScreen(Point p, Point fallback)
        {
            var size = Size;
            Rectangle area;
            try { area = Screen.FromPoint(new Point(p.X + size.Width / 2, p.Y + size.Height / 2)).WorkingArea; }
            catch { area = new Rectangle(0, 0, 1024, 768); }
            if (!area.IntersectsWith(new Rectangle(p, size))) p = fallback;
            int x = Math.Max(area.Left, Math.Min(p.X, area.Right - size.Width));
            int y = Math.Max(area.Top, Math.Min(p.Y, area.Bottom - size.Height));
            return new Point(x, y);
        }

        private void ApplyScale()
        {
            float dpi = ReadDpi();
            _scale = _cfg.ScalePercent / 100f * dpi / 96f;
            ClientSize = new Size((int)Math.Ceiling(Renderer.W * _scale), (int)Math.Ceiling(Renderer.HeightOf(_cfg.Design, _frame) * _scale));
            if (_backdrop != null && !_backdrop.IsDisposed) _backdrop.ClientSize = ClientSize;
            ApplyShape();
            Invalidate();
        }

        /// <summary>The frame, design or size changed, and with it the height. A window that grew is moved back onto the screen,
        /// so the red notification at its bottom is never cut off.</summary>
        private void FitContent()
        {
            var old = ClientSize;
            ApplyScale();
            if (Visible && ClientSize != old) Location = OnScreen(Location, Location);
        }

        /// <summary>Rounded corners on: a window region. Off: no region (square). Interface window and backdrop alike.</summary>
        private void ApplyShape()
        {
            SetShape(this);
            if (_backdrop != null && !_backdrop.IsDisposed)
            {
                SetShape(_backdrop);
                SyncBackdrop();
            }
        }

        private void SetShape(Form f)
        {
            var old = f.Region;
            if (_cfg.Rounded) using (var shape = Renderer.WindowShape(_scale, Renderer.HeightOf(_cfg.Design, _frame))) f.Region = new Region(shape);
            else f.Region = null;
            old?.Dispose();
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
                Guard.Report(Sites.Window, "dpi", ex);
                return 96f;
            }
        }

        // ---------------- data (called from the plugin thread) ----------------
        /// <summary>Called by Plugin.Loop on Mission Planner's plugin thread.</summary>
        public void PostData(MpReader reader, MotorEngine engine)
        {
            if (!_visible || IsDisposed) return;
            // Mission Planner getters run outside the lock, so a slow one never stalls the paint on the UI thread.
            reader.Read(engine, Clock.Seconds);
            // A menu choice takes effect here, on the next tick: limits and motors come from one copy, so they change together.
            var changed = Interlocked.Exchange(ref _forEngine, null);
            if (changed != null) engine.SetConfig(changed);
            engine.SelectFrame(engine.Settings.Frame);
            engine.Update();
            lock (_sync) _pending.From(engine);
            Publish();
        }

        /// <summary>An update failed: show "Plugin error" until the next good PostData, so old values never look live.</summary>
        public void PostFault()
        {
            if (!_visible || IsDisposed) return;
            lock (_sync) _pending.SetFault();
            Publish();
        }

        /// <summary>Hands _pending to the UI thread when something visible changed.</summary>
        private void Publish()
        {
            lock (_sync)
            {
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
                FrameKind frame;
                lock (_sync) { differs = _pending.DataDiffers(_paint); frame = _pending.Frame; }
                // compared with the window size, not the last paint: a paint may already have used the new frame
                if (frame != _frame) { _frame = frame; FitContent(); }
                if (differs) Invalidate();
            }
            catch (Exception ex) { Guard.Report(Sites.Tick, "refresh", ex); }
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
                SnapshotPaint();
                _renderer.Paint(e.Graphics, _scale, _cfg.Design, _paint, _cfg);
                Guard.Ok(Sites.Paint);
            }
            catch (Exception ex)
            {
                Guard.Report(Sites.Paint, "paint", ex);   // a failed paint retries on the next one; the log is throttled
                try { e.Graphics.Clear(BackColor); } catch { }
            }
        }

        /// <summary>Test hook: sets the displayed state directly from an engine.</summary>
        internal void InjectState(MotorEngine engine, bool fault)
        {
            lock (_sync) { _pending.From(engine); if (fault) _pending.SetFault(); }
            if (engine.Frame != _frame) { _frame = engine.Frame; FitContent(); }
        }

        internal HeaderButton HoverForTest { set { _hover = value; } }

        /// <summary>Renders the current state into a bitmap (used by tests and previews).</summary>
        public void RenderTo(Graphics g)
        {
            SnapshotPaint();
            _renderer.Paint(g, _scale, _cfg.Design, _paint, _cfg);
        }

        /// <summary>Copies the latest data plus the UI-thread header state into the paint state.</summary>
        private void SnapshotPaint()
        {
            lock (_sync) _paint.CopyFrom(_pending);
            _paint.Pinned = _cfg.Pinned; _paint.Hover = _hover; _paint.Pressed = _pressed;
        }

        // ---------------- mouse ----------------
        private HeaderButton HitAt(Point client) { return Renderer.HitTest(client.X / _scale, client.Y / _scale); }

        internal override void HandleMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            var hit = HitAt(e.Location);
            if (hit != HeaderButton.None) { _pressed = hit; Invalidate(); return; }
            _dragging = true;
            _dragOffset = new Point(Cursor.Position.X - Left, Cursor.Position.Y - Top);
            Capture = true;
        }

        internal override void HandleMouseMove(MouseEventArgs e)
        {
            if (_dragging && e.Button != MouseButtons.Left) EndDrag();   // released where we could not see it (menu, screen lock)
            if (_dragging)
            {
                var c = Cursor.Position;
                Location = new Point(c.X - _dragOffset.X, c.Y - _dragOffset.Y);
                return;
            }
            var hit = HitAt(e.Location);
            if (hit != _hover) { _hover = hit; Invalidate(); }
        }

        internal override void HandleMouseUp(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            if (_dragging)
            {
                EndDrag();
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

        private void EndDrag()
        {
            _dragging = false;
            Capture = false;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            try
            {
                base.OnMouseLeave(e);
                if (_hover != HeaderButton.None) { _hover = HeaderButton.None; Invalidate(); }
            }
            catch (Exception ex) { Guard.Report(Sites.Mouse, "leave", ex); }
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
            FitContent();
            Commit();
        }

        /// <summary>Motors menu: a fixed frame, or Auto (from the vehicle type).</summary>
        public void SetFrame(FrameKind f)
        {
            if (_cfg.Frame == f) return;
            CloseProfile();   // it shows the old choice
            _cfg.Frame = f;
            Commit();
        }

        // ---------------- copter profiles ----------------
        /// <summary>Copter menu: limits and motors of another copter, at once.</summary>
        public void SwitchProfile(string name)
        {
            CloseProfile();   // an open Edit window must not save the old copter over the new one
            if (_cfg.SwitchTo(name)) CommitProfile();
        }

        /// <summary>From the copter window. False = refused, nothing changed. True = in use; message is then null, or says that the file was not written.</summary>
        internal bool SaveProfile(CopterProfile p, bool isNew, out string message)
        {
            message = _cfg.SaveProfile(p, isNew);
            if (message != null) return false;
            if (!CommitProfile()) message = "Active now, but not saved. See log.";
            return true;
        }

        internal void DeleteProfile()
        {
            CloseProfile();
            if (_cfg.DeleteActive()) CommitProfile();
        }

        private bool CommitProfile()
        {
            bool saved = Commit();
            Invalidate();   // scale and limit tick follow the limits
            return saved;
        }

        private void OpenProfile(bool isNew)
        {
            CloseProfile();
            var p = _profile = new ProfileWindow(this, _cfg, isNew, Guard);
            var area = Screen.FromControl(this).WorkingArea;
            var size = p.GetPreferredSize(Size.Empty);
            p.Location = new Point(Math.Max(area.Left, Math.Min(Left, area.Right - size.Width)), Math.Max(area.Top, Math.Min(Top, area.Bottom - size.Height)));
            p.Show();
        }

        private void CloseProfile()
        {
            var p = _profile;
            _profile = null;
            if (p != null && !p.IsDisposed) p.Close();
        }

        internal ProfileWindow ProfileForTest { get { return _profile != null && !_profile.IsDisposed ? _profile : null; } }

        /// <summary>Background plate opacity (interface stays 100 %). Picking a level leaves the transparent design.</summary>
        public void SetBgOpacity(int percent)
        {
            if (Array.IndexOf(Config.AllowedBgOpacity, percent) < 0) return;
            if (_cfg.BgOpacity == percent && !_cfg.Transparent) return;
            _cfg.BgOpacity = percent;
            _cfg.Transparent = false;
            ApplyLook();
            Commit();
        }

        /// <summary>Transparent design on/off: no background at all, buttons on their own plates.</summary>
        public void ToggleTransparent()
        {
            _cfg.Transparent = !_cfg.Transparent;
            ApplyLook();
            Commit();
        }

        /// <summary>Colour theme (menu): repaints with the same renderer, saves the name.</summary>
        public void SetTheme(Palette theme)
        {
            if (theme == null || ReferenceEquals(theme, _renderer.Theme)) return;
            _cfg.Theme = theme.Name;
            _renderer.SetTheme(theme);
            ApplyLook();
            Commit();
        }

        public void ToggleRounded()
        {
            _cfg.Rounded = !_cfg.Rounded;
            ApplyShape();
            Commit();
        }

        public void TogglePin()
        {
            _cfg.Pinned = !_cfg.Pinned;
            TopMost = _cfg.Pinned;
            SyncBackdrop();
            Commit();
            Invalidate();
        }

        public void SetScale(int percent)
        {
            if (Array.IndexOf(Config.AllowedScales, percent) < 0 || percent == _cfg.ScalePercent) return;
            _cfg.ScalePercent = percent;
            FitContent();
            Commit();
        }

        /// <summary>Pilot closes the window (button or menu): it stays closed next time Mission Planner starts.</summary>
        public void CloseWindow()
        {
            if (_dragging) EndDrag();
            CloseProfile();
            if (Visible) { _cfg.WindowX = Left; _cfg.WindowY = Top; }
            _cfg.Visible = false;
            Save();
            Hide();
        }

        /// <summary>Mission Planner is closing: remember whether the window was open, then hide.</summary>
        public void Shutdown()
        {
            if (_dragging) EndDrag();
            CloseProfile();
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
            _miRounded.Checked = _cfg.Rounded;
            for (int i = 0; i < _miFrames.Length; i++) _miFrames[i].Checked = i == (int)_cfg.Frame;
            var profiles = _cfg.Profiles();
            for (int i = 0; i < _miProfiles.Length; i++)
            {
                _miProfiles[i].Available = i < profiles.Length;
                if (i >= profiles.Length) continue;
                _miProfiles[i].Text = ProfileText(profiles[i]);
                _miProfiles[i].Tag = profiles[i].Name;
                _miProfiles[i].Checked = profiles[i].Name == _cfg.Profile;
            }
            _miCopter.Text = "Copter: " + ProfileText(_cfg.Active);
            _miNewProfile.Enabled = profiles.Length < CopterProfile.MaxCount;
            for (int i = 0; i < _miThemes.Length; i++) _miThemes[i].Checked = ReferenceEquals(Palettes.All[i], _renderer.Theme);
            for (int i = 0; i < _miBgLevels.Length; i++) _miBgLevels[i].Checked = !_cfg.Transparent && Config.AllowedBgOpacity[i] == _cfg.BgOpacity;
            for (int i = 0; i < _miScales.Length; i++) _miScales[i].Checked = Config.AllowedScales[i] == _cfg.ScalePercent;
        }

        private static string ProfileText(CopterProfile p) { return p.Name.Replace("&", "&&") + "  (" + p.Limits + ")"; }

        /// <summary>After a setting changed: refresh the menu ticks, hand the settings to the data thread and write the file (false = not written).</summary>
        private bool Commit()
        {
            UpdateMenuChecks();
            Interlocked.Exchange(ref _forEngine, _cfg.Clone());
            return Save();
        }

        private ToolStripMenuItem Item(string text, object tag = null)
        {
            var item = new ToolStripMenuItem(text) { Tag = tag };
            item.Click += OnMenuItem;
            _handled.Add(item);
            return item;
        }

        private bool Save()
        {
            if (SettingsStore.Save(_settingsPath, _cfg, _log)) return true;
            Guard.Report(Sites.Settings, "save", null);
            return false;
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
                else if (sender == _miRounded) ToggleRounded();
                else if (Array.IndexOf(_miFrames, sender) >= 0) SetFrame((FrameKind)Array.IndexOf(_miFrames, sender));
                else if (sender == _miEditProfile) OpenProfile(false);
                else if (sender == _miNewProfile) OpenProfile(true);
                else if (Array.IndexOf(_miProfiles, sender) >= 0) SwitchProfile((string)((ToolStripItem)sender).Tag);
                else if (Array.IndexOf(_miThemes, sender) >= 0) SetTheme(Palettes.All[Array.IndexOf(_miThemes, sender)]);
                else if (Array.IndexOf(_miBgLevels, sender) >= 0) SetBgOpacity(Config.AllowedBgOpacity[Array.IndexOf(_miBgLevels, sender)]);
                else if ((sender as ToolStripItem)?.Tag is int pct) SetScale(pct);
            }
            catch (Exception ex) { Guard.Report(Sites.Menu, "menu", ex); }
        }

        protected override void Dispose(bool disposing)
        {
            try
            {
                if (disposing)
                {
                    _visible = false;
                    CloseProfile();
                    // Break every path from static WinForms tables (ToolStripManager) back to this window.
                    ContextMenuStrip = null;
                    foreach (var item in _handled) item.Click -= OnMenuItem;
                    _miMotors.DropDownItems.Clear();
                    _miCopter.DropDownItems.Clear();
                    _profileLine.Dispose();
                    _miTheme.DropDownItems.Clear();
                    _miBg.DropDownItems.Clear();
                    _miSize.DropDownItems.Clear();
                    foreach (var item in _handled) item.Dispose();
                    if (_backdrop != null)
                    {
                        Owner = null;
                        _backdrop.ContextMenuStrip = null;
                        var oldB = _backdrop.Region;
                        _backdrop.Dispose();
                        oldB?.Dispose();
                    }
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
            catch (Exception ex) { Guard.Report(Sites.Window, "dispose", ex); }
        }
    }
}
