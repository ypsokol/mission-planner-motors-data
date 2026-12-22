using System;
using System.IO;
using System.Windows.Forms;
using MotorGuard.Core;

namespace MotorGuard.Plugin
{
    /// <summary>
    /// Mission Planner entry point. The only change made to Mission Planner is one item in the
    /// Flight Data map right-click menu (added in Loaded, removed in Exit). No events on Mission Planner
    /// objects, no hooks, no P/Invoke, no settings or parameter access; telemetry is read only.
    /// Every lifecycle method returns true, even after a caught fault.
    /// </summary>
    public sealed class MotorGuardPlugin : MissionPlanner.Plugin.Plugin
    {
        private const int BackoffAfterFaults = 50;  // ~5 s of consecutive read faults at 10 Hz -> read at 1 Hz until a read succeeds
        private const int BackoffDivider = 10;

        private ILogSink _log;
        private FaultGuard _guard;
        private Config _cfg;
        private string _settingsPath;
        private MotorEngine _engine;
        private MpReader _reader;
        private MotorWindow _window;
        private ToolStripMenuItem _menuItem;
        private ContextMenuStrip _hostMenu;
        private int _loopCount;
        private volatile bool _exiting;

        public override string Name { get { return Edition.PluginName; } }

        public override string Version
        {
            get
            {
                try { return typeof(MotorGuardPlugin).Assembly.GetName().Version.ToString(3); }
                catch { return "?"; }
            }
        }

        public override string Author { get { return "MotorGuard"; } }

        public override bool Init()
        {
            try
            {
                string dir;
                try { dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Edition.DataFolder); }
                catch { dir = Path.Combine(Path.GetTempPath(), Edition.DataFolder); }
                _log = new FileLog(Path.Combine(dir, Edition.LogFile));
                _guard = new FaultGuard(_log, Edition.LogTag);
                _settingsPath = Path.Combine(dir, Edition.SettingsFile);
                _cfg = SettingsStore.Load(_settingsPath, _log);
                _engine = new MotorEngine(_cfg);
                _reader = new MpReader(_guard);
                loopratehz = 10;   // Mission Planner calls Loop() 10 times per second on its plugin thread
                _guard.Info("init " + Version);
            }
            catch (Exception ex)
            {
                Report(Sites.Init, "init", ex);
            }
            return true;
        }

        public override bool Loaded()
        {
            try
            {
                if (_guard == null) Init();
                var menu = FindMapMenu();
                if (menu == null)
                {
                    _guard.Info("map menu not found; window only reopens if it was open last time");
                    RestoreWindow();
                    return true;
                }
                if (menu.InvokeRequired) menu.BeginInvoke(new MethodInvoker(() => { AddMenuItem(menu); RestoreWindow(); }));
                else { AddMenuItem(menu); RestoreWindow(); }
            }
            catch (Exception ex)
            {
                Report(Sites.Loaded, "loaded", ex);
            }
            return true;
        }

        /// <summary>Reads Host.FDMenuMap (getter only). Returns null when this Mission Planner build has no such menu.</summary>
        private ContextMenuStrip FindMapMenu()
        {
            object host = Host;
            if (host == null) return null;
            var getter = Getters.Object(host.GetType(), MpNames.HostMapMenu);
            return getter != null ? getter(host) as ContextMenuStrip : null;
        }

        private void AddMenuItem(ContextMenuStrip menu)
        {
            try
            {
                if (_menuItem != null || menu.IsDisposed) return;
                _menuItem = new ToolStripMenuItem(Edition.MenuText);
                _menuItem.Click += OnMenuClick;   // our own item: the only event handler, on our own object
                menu.Items.Add(_menuItem);
                _hostMenu = menu;
                _guard.Info("map menu item added");
            }
            catch (Exception ex)
            {
                Report(Sites.Loaded, "add menu", ex);
            }
        }

        private void OnMenuClick(object sender, EventArgs e)
        {
            try { OpenWindow(); }
            catch (Exception ex) { Report(Sites.MenuClick, "open window", ex); }
        }

        /// <summary>Reopens the window at start-up if it was open when Mission Planner last closed. UI thread.</summary>
        private void RestoreWindow()
        {
            try
            {
                if (_cfg != null && _cfg.Visible) { OpenWindow(); _guard.Info("window restored (was open at last exit)"); }
            }
            catch (Exception ex) { Report(Sites.Loaded, "restore window", ex); }
        }

        private void OpenWindow()
        {
            if (_exiting) return;
            if (_window == null || _window.IsDisposed)
                _window = new MotorWindow(_cfg, _settingsPath, _guard, _log);
            _window.ShowNear(Cursor.Position);
        }

        /// <summary>Mission Planner's plugin thread, 10 Hz. Reads telemetry only while the window is open.</summary>
        public override bool Loop()
        {
            try
            {
                var w = _window;
                if (w == null || _exiting || !w.IsShown || _reader == null) return true;
                // Mission Planner objects throwing (e.g. during reconnect) is not our fault and never stops the plugin:
                // after many faults in a row reads slow to 1 Hz (exceptions are expensive) and recover on the first good read.
                _loopCount++;
                if (_guard.Consecutive(Sites.Reader) >= BackoffAfterFaults && _loopCount % BackoffDivider != 0) return true;
                w.PostData(_reader, _engine);
                _guard.Ok(Sites.Tick);
            }
            catch (Exception ex)
            {
                Report(Sites.Tick, "loop", ex);
                try { _window?.PostFault(); }
                catch (Exception ex2) { Report(Sites.Tick, "show fault", ex2); }
            }
            return true;
        }

        public override bool Exit()
        {
            _exiting = true;
            try
            {
                var item = _menuItem;
                var menu = _hostMenu;
                var w = _window;
                MethodInvoker cleanup = () =>
                {
                    try
                    {
                        if (item != null)
                        {
                            item.Click -= OnMenuClick;
                            if (menu != null && !menu.IsDisposed) menu.Items.Remove(item);
                            item.Dispose();
                        }
                        if (w != null && !w.IsDisposed) { w.Shutdown(); w.Dispose(); }
                    }
                    catch (Exception ex) { Report(Sites.Exit, "cleanup", ex); }
                };
                // Exit runs on the plugin thread: marshal to whichever of our window / the map menu has a UI handle.
                Control owner = w != null && !w.IsDisposed && w.IsHandleCreated ? w
                    : menu != null && !menu.IsDisposed && menu.IsHandleCreated ? (Control)menu : null;
                if (owner != null && owner.InvokeRequired) owner.BeginInvoke(cleanup);
                else cleanup();
                _menuItem = null; _hostMenu = null; _window = null;
                _guard?.Info("exit");
            }
            catch (Exception ex)
            {
                Report(Sites.Exit, "exit", ex);
            }
            return true;
        }

        private void Report(int site, string where, Exception ex)
        {
            try { _guard?.Report(site, where, ex); } catch { }
        }

        // Test access
        internal MotorWindow Window { get { return _window; } }
        internal MotorEngine Engine { get { return _engine; } }
        internal ToolStripMenuItem MenuItem { get { return _menuItem; } }
        internal string SettingsPath { get { return _settingsPath; } }
    }
}
