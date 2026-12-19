using System;

namespace MotorGuard.Plugin
{
    /// <summary>
    /// The themes in the menu. To add one: write a <see cref="Palette"/> class in Themes/ and add it to
    /// <see cref="All"/>. The first one is the default.
    /// </summary>
    internal static class Palettes
    {
        /// <summary>Every theme, in menu order; the first is the default.</summary>
        internal static readonly Palette[] All = Sealed(new Classic(), new Improved(), new Graphite(), new NightOps(), new HighContrast(), new Ocean(), new WarmSand());

        /// <summary>The theme used when none is saved or the saved name is unknown.</summary>
        internal static Palette Default { get { return All[0]; } }

        /// <summary>The theme with this name (any letter case), or <see cref="Default"/>.</summary>
        internal static Palette Find(string name)
        {
            string wanted = name == null ? null : name.Trim();
            foreach (Palette p in All)
                if (string.Equals(p.Name, wanted, StringComparison.OrdinalIgnoreCase)) return p;
            return Default;
        }

        private static Palette[] Sealed(params Palette[] palettes)
        {
            foreach (Palette p in palettes) p.Seal();
            return palettes;
        }
    }
}
