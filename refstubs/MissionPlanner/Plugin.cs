// Mirrors the public shape of MissionPlanner/Plugin/Plugin.cs and PluginHost (only what MotorGuard links against).
using System;
using System.Reflection;
using System.Windows.Forms;

namespace MissionPlanner.Plugin
{
    public abstract class Plugin
    {
        public Assembly Assembly = null;
        public PluginHost Host { get; internal set; }
        public abstract string Name { get; }
        public abstract string Version { get; }
        public abstract string Author { get; }
        public virtual DateTime NextRun { get; set; }
        public virtual float loopratehz { get; set; }
        public abstract bool Init();
        public abstract bool Loaded();
        public virtual bool SetupUI(int gui = 0, object data = null) { return true; }
        public virtual bool Loop() { return true; }
        public abstract bool Exit();
    }

    public class PluginHost
    {
        public ContextMenuStrip FDMenuMap { get { return null; } }
    }
}
