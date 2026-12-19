using System;
using System.Drawing;

namespace MotorGuard.Plugin
{
    /// <summary>
    /// One colour theme (shape taken from DESIGN.md section 4). A theme is a small class that sets only the colours
    /// that differ from the defaults below; <see cref="Seal"/> derives the rest. Only colours live here: sizes, fonts
    /// and drawing stay in the renderer. Green / yellow / red are statuses of a value, nowhere else.
    /// </summary>
    internal abstract class Palette
    {
        /// <summary>Name shown in the menu and saved in the settings file.</summary>
        public string Name { get; }

        // Window.
        public Color Background { get; protected set; }
        public Color ChromeLine { get; protected set; } = Rgb(0x27292F);   // header line, frame arms, hairlines
        public Color Border { get; protected set; } = Rgb(0x33363F);       // rim of the see-through plates
        public Color FooterText { get; protected set; } = Rgb(0x7D828D);   // small grey text, labels
        public Color ButtonIcon { get; protected set; } = Rgb(0xA3A8B3);   // header icons
        public Color ButtonBack { get; protected set; } = Rgb(0x272930);   // see-through plates
        public Color ButtonHover { get; protected set; } = Rgb(0x383B45);  // header button hover

        // Motor rings and tapes.
        public Color Slate { get; protected set; }                         // ring disc, tape track
        public Color Track { get; protected set; }                         // empty arc track, frame body
        public Color Value { get; protected set; } = Color.White;          // ordinary value text
        public Color InactiveValue { get; protected set; } = Rgb(0x7E838E); // stale or unknown
        public Color Green { get; protected set; } = Rgb(0x8BD45B);
        public Color Yellow { get; protected set; } = Rgb(0xF5C542);
        public Color Red { get; protected set; } = Rgb(0xFF6B6B);
        public Color GpsBad { get; protected set; } = Rgb(0xD63038);       // red message strip

        // MotorGuard's own alarm tokens: derived by Seal() unless a theme sets them.
        public Color PlateHover { get; protected set; }                    // = ButtonHover
        public Color AlarmRim { get; protected set; }                      // = Red
        public Color AlarmText { get; protected set; }                     // white over Red, 75 %
        public Color AlarmLabel { get; protected set; }                    // white over Red, 55 %
        public Color AlarmGlowTop { get; protected set; }                  // GpsBad over black, 71 %
        public Color AlarmGlowBottom { get; protected set; }               // GpsBad over black, 31 %
        public Color AlarmGlowTapeBottom { get; protected set; }           // GpsBad over black, 32 %
        public Color OkOnRed { get; protected set; }                       // white over Green, 20 %
        public Color AmberOnRed { get; protected set; }                    // white over Yellow, 20 %
        public Color RedOnRed { get; protected set; }                      // white over Red, 82 %

        protected Palette(string name) { Name = name; }

        /// <summary>Opaque colour from 0xRRGGBB.</summary>
        protected static Color Rgb(int rgb) { return Color.FromArgb((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF); }

        /// <summary>fg over bg at the given share of fg.</summary>
        internal static Color Blend(Color fg, Color bg, double alpha)
        {
            return Color.FromArgb(
                (int)Math.Round((fg.R * alpha) + (bg.R * (1 - alpha))),
                (int)Math.Round((fg.G * alpha) + (bg.G * (1 - alpha))),
                (int)Math.Round((fg.B * alpha) + (bg.B * (1 - alpha))));
        }

        /// <summary>Fills every colour the theme left unset from its base colours. Runs once, from <see cref="Palettes"/>.</summary>
        internal void Seal()
        {
            if (PlateHover.IsEmpty) PlateHover = ButtonHover;
            if (AlarmRim.IsEmpty) AlarmRim = Red;
            if (AlarmText.IsEmpty) AlarmText = Blend(Color.White, Red, 0.75);
            if (AlarmLabel.IsEmpty) AlarmLabel = Blend(Color.White, Red, 0.55);
            if (AlarmGlowTop.IsEmpty) AlarmGlowTop = Blend(GpsBad, Color.Black, 0.71);
            if (AlarmGlowBottom.IsEmpty) AlarmGlowBottom = Blend(GpsBad, Color.Black, 0.31);
            if (AlarmGlowTapeBottom.IsEmpty) AlarmGlowTapeBottom = Blend(GpsBad, Color.Black, 0.32);
            if (OkOnRed.IsEmpty) OkOnRed = Blend(Color.White, Green, 0.2);
            if (AmberOnRed.IsEmpty) AmberOnRed = Blend(Color.White, Yellow, 0.2);
            if (RedOnRed.IsEmpty) RedOnRed = Blend(Color.White, Red, 0.82);
        }
    }
}
