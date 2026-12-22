using System;

namespace MotorGuard.Core
{
    /// <summary>Frame types. Motor numbers follow ArduPilot's X order of each frame.</summary>
    public enum FrameKind { Auto = 0, QuadX = 1, HexaX = 2, OctoX = 3, X8 = 4 }

    /// <summary>
    /// What is known about each frame type (index = FrameKind). A new type = one entry in each array here,
    /// a rule in Auto() if Mission Planner can tell it apart, and one row in the plugin's FrameLayout.
    /// </summary>
    public static class Frames
    {
        /// <summary>Values of "frame=" in the settings file.</summary>
        public static readonly string[] Keys = { "auto", "quad_x", "hexa_x", "octo_x", "x8" };
        /// <summary>Menu texts.</summary>
        public static readonly string[] Names = { "Auto (from vehicle)", "4 - Quad X", "6 - Hexa X", "8 - Octo X", "8 - X8 coaxial" };
        private static readonly int[] Counts = { 4, 4, 6, 8, 8 };

        public static int Count(FrameKind f) { return Counts[(int)f]; }

        /// <summary>
        /// Frame from the vehicle type (MAV_TYPE in the heartbeat) and the frame text ArduPilot sends on connect.
        /// A flat octo and an X8 have the same type; only the text tells them apart ("Frame: OCTAQUAD/X", Copter 4.0
        /// "OCTA_QUAD"). Mission Planner overwrites that text with any message containing "frame", so a text that
        /// names no octo keeps the current frame. An unknown type keeps it too.
        /// </summary>
        public static FrameKind Auto(int vehicleType, string frameText, FrameKind current)
        {
            switch (vehicleType)
            {
                case 2: return FrameKind.QuadX;
                case 13: return FrameKind.HexaX;
                case 14:
                    if (Has(frameText, "OCTAQUAD") || Has(frameText, "OCTA_QUAD")) return FrameKind.X8;
                    if (Has(frameText, "OCTA")) return FrameKind.OctoX;
                    return current == FrameKind.X8 ? FrameKind.X8 : FrameKind.OctoX;
                default: return current;
            }
        }

        private static bool Has(string text, string word)
        {
            return text != null && text.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
