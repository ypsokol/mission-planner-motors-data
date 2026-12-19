using System.Diagnostics;

namespace MotorGuard.Core
{
    /// <summary>Monotonic seconds since the plugin loaded. Environment.TickCount wraps negative after 24.9 days of PC uptime.</summary>
    public static class Clock
    {
        private static readonly Stopwatch Watch = Stopwatch.StartNew();
        public static double Seconds { get { return Watch.ElapsedTicks / (double)Stopwatch.Frequency; } }
    }
}
