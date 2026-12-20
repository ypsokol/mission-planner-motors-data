namespace MotorGuard.Plugin
{
    /// <summary>DESIGN.md theme: very dark, muted statuses, for night flying.</summary>
    internal sealed class NightOps : Palette
    {
        public NightOps() : base("Night ops")
        {
            Background = Rgb(0x0B0C0F);
            ChromeLine = Rgb(0x16181D);
            Border = Rgb(0x22252B);
            FooterText = Rgb(0x737B87);
            Slate = Rgb(0x15171C);
            Track = Rgb(0x0A0D12);
            Green = Rgb(0x6FB04A);
            Yellow = Rgb(0xD9A93A);
            Red = Rgb(0xE0605F);
        }
    }
}
