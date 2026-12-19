namespace MotorGuard.Plugin
{
    /// <summary>The look before themes existed (1.4.0). Every colour is set, so nothing is derived.</summary>
    internal sealed class Classic : Palette
    {
        public Classic() : base("Classic")
        {
            Background = Rgb(0x121418);
            ChromeLine = Rgb(0x2C313A);
            Border = Rgb(0x4A5260);
            FooterText = Rgb(0x8D96A3);
            ButtonIcon = Rgb(0x8D96A3);
            ButtonBack = Rgb(0x1E2229);
            ButtonHover = Rgb(0x20242B);
            PlateHover = Rgb(0x2C323C);
            Slate = Rgb(0x1A1D23);
            Track = Rgb(0x20242B);
            Value = Rgb(0xECEFF3);
            InactiveValue = Rgb(0x5A6270);
            Green = Rgb(0x3DBE84);
            Yellow = Rgb(0xF5B53D);
            Red = Rgb(0xF0544C);
            GpsBad = Rgb(0xC7313A);
            AlarmRim = Rgb(0xFF5A5F);
            AlarmText = Rgb(0xFFD3CC);
            AlarmLabel = Rgb(0xFFB3AA);
            AlarmGlowTop = Rgb(0x8E2430);
            AlarmGlowBottom = Rgb(0x3E0B10);
            AlarmGlowTapeBottom = Rgb(0x400C11);
            OkOnRed = Rgb(0x5EE0A2);
            AmberOnRed = Rgb(0xFFC64D);
            RedOnRed = Rgb(0xFFE1DC);
        }
    }
}
