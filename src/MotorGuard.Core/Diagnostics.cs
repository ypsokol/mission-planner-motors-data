using System;
using System.IO;
using System.Text;

namespace MotorGuard.Core
{
    public interface ILogSink
    {
        void Write(string line);
    }

    /// <summary>Size-capped log file with one rotation. Every failure inside is swallowed.</summary>
    public sealed class FileLog : ILogSink
    {
        private readonly string _path;
        private readonly long _maxBytes;
        private readonly object _lock = new object();

        public FileLog(string path, long maxBytes = 256 * 1024)
        {
            _path = path;
            _maxBytes = maxBytes;
        }

        public string Path { get { return _path; } }

        public void Write(string line)
        {
            try
            {
                lock (_lock)
                {
                    var dir = System.IO.Path.GetDirectoryName(_path);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    var fi = new FileInfo(_path);
                    if (fi.Exists && fi.Length > _maxBytes)
                    {
                        var old = _path + ".1";
                        if (File.Exists(old)) File.Delete(old);
                        File.Move(_path, old);
                    }
                    File.AppendAllText(_path, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " " + line + "\r\n", Encoding.UTF8);
                }
            }
            catch
            {
                // Logging must never break the plugin.
            }
        }
    }

    /// <summary>
    /// Counts and logs faults per entry point. Logs the first few of each site, then every 100th,
    /// so a fault in a 10 Hz timer cannot flood the disk.
    /// </summary>
    public sealed class FaultGuard
    {
        public const int SiteCount = 16;
        private readonly ILogSink _log;
        private readonly string _tag;
        private readonly int[] _counts = new int[SiteCount];
        private readonly int[] _consecutive = new int[SiteCount];

        public FaultGuard(ILogSink log, string tag)
        {
            _log = log;
            _tag = tag;
        }

        public int Total { get; private set; }

        public int Count(int site) { return (uint)site < SiteCount ? _counts[site] : 0; }
        public int Consecutive(int site) { return (uint)site < SiteCount ? _consecutive[site] : 0; }

        public void Ok(int site)
        {
            if ((uint)site < SiteCount) _consecutive[site] = 0;
        }

        /// <summary>Records a fault. Never throws. Returns the consecutive fault count for the site.</summary>
        public int Report(int site, string where, Exception ex)
        {
            try
            {
                if ((uint)site >= SiteCount) site = SiteCount - 1;
                Total++;
                int n = ++_counts[site];
                int c = ++_consecutive[site];
                if (n <= 5 || n % 100 == 0)
                {
                    var msg = ex == null ? "(no exception)" : ex.GetType().Name + ": " + ex.Message + " | " + Shorten(ex.StackTrace);
                    _log?.Write("[" + _tag + "] fault #" + n + " in " + where + ": " + msg);
                }
                return c;
            }
            catch
            {
                return 1;
            }
        }

        public void Info(string message)
        {
            try { _log?.Write("[" + _tag + "] " + message); } catch { }
        }

        private static string Shorten(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            s = s.Replace("\r", " ").Replace("\n", " ");
            return s.Length > 600 ? s.Substring(0, 600) : s;
        }
    }

    /// <summary>Settings file IO: read tolerant, write atomic (temp file then replace).</summary>
    public static class SettingsStore
    {
        public static Config Load(string path, ILogSink log)
        {
            try
            {
                if (!File.Exists(path)) return Config.Parse(null, out _);
                var fi = new FileInfo(path);
                if (fi.Length > 64 * 1024) { log?.Write("settings file too large, using defaults"); return Config.Parse(null, out _); }
                var text = File.ReadAllText(path, Encoding.UTF8);
                var c = Config.Parse(text, out int bad, out string rejected);
                if (bad > 0) log?.Write("settings: ignored " + bad + " bad line(s)" + (rejected.Length > 0 ? ": " + rejected.Replace(" ", ", ") : ""));
                return c;
            }
            catch (Exception ex)
            {
                log?.Write("settings read failed, using defaults: " + ex.GetType().Name + ": " + ex.Message);
                return Config.Parse(null, out _);
            }
        }

        public static bool Save(string path, Config cfg, ILogSink log)
        {
            string tmp = path + ".tmp";
            try
            {
                var dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                using (var f = new FileStream(tmp, FileMode.Create, FileAccess.Write))
                {
                    var bytes = new UTF8Encoding(false).GetBytes(cfg.Serialize());
                    f.Write(bytes, 0, bytes.Length);
                    f.Flush(true);   // on the disk before it replaces the old file: a power cut must not lose the limits
                }
                if (File.Exists(path))
                {
                    try { File.Replace(tmp, path, null); }
                    catch (PlatformNotSupportedException) { File.Delete(path); File.Move(tmp, path); }
                }
                else File.Move(tmp, path);
                return true;
            }
            catch (Exception ex)
            {
                log?.Write("settings write failed: " + ex.GetType().Name + ": " + ex.Message);
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                return false;
            }
        }
    }

    /// <summary>Pre-built number strings so painting never allocates.</summary>
    public static class NumberText
    {
        public const int Max = 999;
        public const string Unknown = "—";
        private static readonly string[] Plain = Build("");
        private static readonly string[] Degree = Build("°");
        private static readonly string[] NegDegree = BuildNeg("°");

        private static string[] BuildNeg(string suffix)
        {
            var a = new string[100];
            for (int i = 1; i < 100; i++) a[i] = "-" + i.ToString(System.Globalization.CultureInfo.InvariantCulture) + suffix;
            a[0] = "0" + suffix;
            return a;
        }

        private static string[] Build(string suffix)
        {
            var a = new string[Max + 1];
            for (int i = 0; i <= Max; i++) a[i] = i.ToString(System.Globalization.CultureInfo.InvariantCulture) + suffix;
            return a;
        }

        public static int Round(float v)
        {
            if (float.IsNaN(v) || float.IsInfinity(v)) return int.MinValue;
            double r = Math.Round(v, MidpointRounding.AwayFromZero);
            if (r < -Max) return -Max;
            return r > Max ? Max : (int)r;
        }

        public static string Of(int v) { return v == int.MinValue ? Unknown : v < 0 ? "0" : Plain[v > Max ? Max : v]; }
        public static string Deg(int v)
        {
            if (v == int.MinValue) return Unknown;
            if (v < 0) return NegDegree[v < -99 ? 99 : -v];
            return Degree[v > Max ? Max : v];
        }
    }
}
