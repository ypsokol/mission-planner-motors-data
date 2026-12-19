namespace MotorGuard.Plugin
{
    /// <summary>DESIGN.md theme: black window, brightest statuses.</summary>
    internal sealed class HighContrast : Palette
    {
        public HighContrast() : base("High contrast")
        {
            Background = Rgb(0x000000);
            ChromeLine = Rgb(0x2A2D34);
            Border = Rgb(0x454A55);
            FooterText = Rgb(0xB0B7C2);
            ButtonBack = Rgb(0x1C1C1C);
            ButtonHover = Rgb(0x3A3A3A);
            Slate = Rgb(0x111111);
            Track = Rgb(0x000000);
            Green = Rgb(0x7CFF4D);
            Yellow = Rgb(0xFFE01A);
            Red = Rgb(0xFF5252);
        }
    }
}
