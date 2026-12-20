# Design rules for Mission Planner plugin windows

> **MotorGuard** uses only the colour system of this file (sections 2 to 4: `Palette`, one class per theme, `Palettes.All`, menu choice saved by name). Layout, fonts, cards and icons here are QuickData's own. The token mapping is in `CLAUDE.md` ("Theme tokens").

For every Mission Planner plugin by the same owner, so they look and behave like one family.
**QuickData is the reference.** If this file and QuickData's code disagree, the code wins: fix this file.
The tables and code blocks below are copied from the real files (Palette.cs, Themes/, Theme.cs,
WindowLayout.cs, ThemeTests.cs), so copy from here, not from memory. Plugin rules (read-only, guards, audit)
are in `CLAUDE.md` and the `mission-planner-plugin` skill; this file is only about how a window looks and
behaves.

## 1. Principles

1. Read at a glance, in flight, at arm's length: big values, small labels, nothing decorative.
2. **Colour means something.** Green / yellow / red / cold-blue are statuses of a value, nowhere else.
3. Nothing moves or changes size because a value changed. Text size depends on Windows scaling only,
   never on the window size.
4. Honest numbers: unknown is `--`, old data is grey, an uncertain value says so (`≤0°`, `OVER 327 A`).
5. No per-frame allocations; cache what does not change; repaint only changed rows.
6. Show the design first (rendered by the real renderer, with a small preview); build after "Build".

## 2. Colour rules

- **Statuses only for values.** Green = good, yellow = warning, red = critical, cold blue = cold pack.
  Never for modes, buttons, borders, icons that carry no value, or decoration.
- **Grey = stale or unknown.** Link lost or data older than the stale time: the last values stay, greyed
  (`Inactive*` tokens). `--` only when there is no value yet.
- **Categories never reuse a status colour.** Mode cards, for example, use bronze, cyan, blue, violet,
  dark red; each theme keeps them more than 120 apart (sum of the RGB differences) from green, yellow
  and red. A test enforces this for every theme.
- **Contrast.** Labels and values at least 4.5:1 on their own card; white text on a mode card at least 3:1
  (it is 18 px bold). A test enforces this for every theme.
- **Units** take the value's colour; beside a white value they are a softer white (white over the card, 78 %).
- **Solid backgrounds.** No transparency (it needs P/Invoke). The window is darker than its cards so they stand out.
- **Card roles:** main card (the one number group the pilot flies by) gets the accent gradient; power card
  and bar cards are dark and calm; a status strip takes the whole strip's colour (not just a dot).

## 3. Theme tokens

Every colour a theme can set. A theme lists only what differs from the base defaults below, so a new
theme is about twenty lines. "derived" means the base class computes it (second table). `Blue` is the RTL mode card colour too (a theme with a blue main card makes it violet, as Ocean does).

| Token | Role | Improved | Graphite | Night ops | High contrast | Ocean | Warm sand |
|---|---|---|---|---|---|---|---|
| Background | window and title bar | #1C1E24 | #17181B | #0B0C0F | #000000 | #0B1622 | #1F1A14 |
| ChromeLine | line under the title bar | #27292F | #222428 | #16181D | #2A2D34 | #162434 | #2A241C |
| Border | window border | #33363F | #2E3036 | #22252B | #454A55 | #243649 | #3A3228 |
| TitleText | title text | #E6E8EC | #E6E8EC | #C9CDD4 | #E6E8EC | #E6E8EC | #E6E8EC |
| FooterText | footer text, small grey text | #7D828D | #7D828D | #737B87 | #B0B7C2 | #7D828D | #9A917F |
| ButtonIcon | top-bar button icons | #A3A8B3 | #A3A8B3 | #A3A8B3 | #A3A8B3 | #A3A8B3 | #A3A8B3 |
| ButtonBack | top-bar button background | #272930 | #272930 | #272930 | #1C1C1C | #272930 | #2D271F |
| ButtonHover | button hover | #383B45 | #383B45 | #383B45 | #3A3A3A | #383B45 | #40382C |
| CloseHover | close button hover | #C42B1C | #C42B1C | #C42B1C | #C42B1C | #C42B1C | #C42B1C |
| TealTop | main card gradient, top | #167C8A | #3C6A8C | #0F4A53 | #00626F | #1B6AAE | #7A6A3A |
| TealBottom | main card gradient, bottom | #10686F | #2F5675 | #0B3F47 | #00525D | #155A95 | #665830 |
| LabelAlpha | white share in main-card labels | 0.88 | 0.88 | 0.82 | 0.9 | 0.88 | 0.88 |
| Slate | power card | #1D2C3D | #26282D | #15171C | #111111 | #14263A | #2B261E |
| SlateLabel | power card labels | #B4BDC9 | #B0B5BD | #8F98A5 | #C8CDD6 | #A9BACD | #C2B8A3 |
| Navy | bar cards (battery, time) | #1D2C3D | #23262B | #12161C | #0A1A33 | #0F2236 | #2A241B |
| NavyLabel | bar card labels | #B4C1D0 | #B0B5BD | #8F98A5 | #C8D2E4 | #A9BACD | #C2B8A3 |
| Track | empty bar track | #131B27 | #14161A | #0A0D12 | #000000 | #08111B | #171310 |
| GpsGood | good-status strip (whole strip) | #23753A | #2A7A43 | #1F5E2D | #0B7A1E | #23753A | #3A7536 |
| GpsWarning | warning strip | #F5C542 | #F5C542 | #F5C542 | #F5C542 | #F5C542 | #F5C542 |
| GpsBad | bad strip | #D63038 | #D63038 | #D63038 | #D63038 | #D63038 | #D63038 |
| GpsDarkText | dark text on yellow | #1D1E22 | #1D1E22 | #1D1E22 | #1D1E22 | #1D1E22 | #1D1E22 |
| HealthCalmText | calm health line text | #D5D9E0 | #D5D9E0 | #D5D9E0 | #D5D9E0 | #D5D9E0 | #D5D9E0 |
| ThresholdMark | threshold tick on bars | #FFFFFF @35% | #FFFFFF @35% | #FFFFFF @35% | #FFFFFF @35% | #FFFFFF @35% | #FFFFFF @35% |
| Value | ordinary value text | #FFFFFF | #FFFFFF | #FFFFFF | #FFFFFF | #FFFFFF | #FFFFFF |
| Green | status: good | #8BD45B | #8BD45B | #6FB04A | #7CFF4D | #8BD45B | #9ACD5B |
| Yellow | status: warning | #F5C542 | #F5C542 | #D9A93A | #FFE01A | #F5C542 | #F2C14E |
| Red | status: critical | #FF6B6B | #FF6B6B | #E0605F | #FF5252 | #FF6B6B | #FF7066 |
| Blue | mode text tone (RTL-like) | #2F7CE8 | #4B8DD1 | #2866B8 | #1F6FEB | #7A5AF0 | #3F7FD0 |
| Violet | mode text tone (accent) | #A891FF | #A891FF | #A891FF | #A891FF | #E08AD6 | #A891FF |
| Cold | status: cold (temperature) | #7DB8FF | #7DB8FF | #7DB8FF | #8EC5FF | #7DB8FF | #7DB8FF |
| ModeAuto | mode card: automatic | #8A5A2B | #8A5A2B | #6E4723 | #8A5A2B | #8A5A2B | #8A5A2B |
| ModeLoiter | mode card: hold | #0B86A6 | #0B86A6 | #0A6B85 | #0B86A6 | #0B86A6 | #0B86A6 |
| ModeDanger | mode card: manual / dangerous | #9E1F2A | #9E1F2A | #7E1822 | #9E1F2A | #9E1F2A | #9E1F2A |
| ModeAltHoldTop | mode card accent gradient, top | #8C6CFF | #8C6CFF | #6F55CC | #8C6CFF | #C65BB8 | #8C6CFF |
| ModeAltHoldBottom | mode card accent gradient, bottom | #6345E0 | #6345E0 | #4E37AD | #6345E0 | #A2409A | #6345E0 |
| InactiveCard | stale card | #30333C | #30333C | #30333C | #30333C | #30333C | #30333C |
| InactivePowerCard | stale power card | #262931 | #262931 | #262931 | #262931 | #262931 | #262931 |
| InactiveNavy | stale bar card | #262931 | #262931 | #262931 | #262931 | #262931 | #262931 |
| InactiveValue | stale value text | #7E838E | #7E838E | #7E838E | #7E838E | #7E838E | #7E838E |
| InactiveLabel | stale labels | #646973 | #646973 | #646973 | #646973 | #646973 | #646973 |
| ModeOther | mode card: any other mode (default = Slate) | #2A2D36 | #33363D | #1D2026 | #2A2A2A | #1B3047 | #3A3328 |

Derived tokens (computed once in `Palette.Seal()` unless a theme sets them):

| Token | Derived as |
|---|---|
| Chrome | = Background |
| Teal | blend of TealTop and TealBottom, 50 % |
| TealLabel | white over Teal at LabelAlpha |
| TealUnit | white over Teal, 78 % |
| TealSeparator | white over Teal, 16 % |
| SlateUnit | white over Slate, 78 % |
| SlateSeparator | white over Slate, 7 % |
| NavyUnit | white over Navy, 78 % |
| HealthCalm | = Slate |
| ModeRtl | = Blue |
| ModeAltHold | blend of ModeAltHoldTop and Bottom, 50 % |
| ModeOther | = Slate |
| InactiveSeparator | white over InactiveCard, 6 % |

## 4. Theme pattern (copy-ready)

One class per theme, one list, one static facade. Rename the namespace; keep the shapes.
Adding a theme = a new class + one line in `Palettes.All`. The first one is the default.

### Palette base class (`Palette.cs`)

```csharp
using System.Drawing;

namespace QuickData.Plugin
{
    /// <summary>
    /// One colour theme. A theme is a small class: it sets the colours that differ in its constructor.
    /// Every colour has a default (the original teal-on-slate look) or is derived from the base colours
    /// by <see cref="Palettes"/>, so a new theme needs about twenty values. A test checks every theme
    /// in <see cref="Palettes.All"/>: all colours set, readable labels, mode colours distinct from statuses.
    /// </summary>
    internal abstract class Palette
    {
        /// <summary>Name shown in the menu and saved in the settings file.</summary>
        public string Name { get; }

        // Window and title bar.
        public Color Background { get; protected set; }
        public Color ChromeLine { get; protected set; } = Rgb(0x27292F);
        public Color Border { get; protected set; } = Rgb(0x33363F);
        public Color TitleText { get; protected set; } = Rgb(0xE6E8EC);
        public Color FooterText { get; protected set; } = Rgb(0x7D828D);
        public Color ButtonIcon { get; protected set; } = Rgb(0xA3A8B3);
        public Color ButtonBack { get; protected set; } = Rgb(0x272930);
        public Color ButtonHover { get; protected set; } = Rgb(0x383B45);
        public Color CloseHover { get; protected set; } = Rgb(0xC42B1C);

        // Flight card (a soft top-to-bottom shade) and the share of white in its labels.
        public Color TealTop { get; protected set; }
        public Color TealBottom { get; protected set; }
        public double LabelAlpha { get; protected set; } = 0.66;

        // Power card, battery and time cards, bars.
        public Color Slate { get; protected set; }
        public Color SlateLabel { get; protected set; }
        public Color Navy { get; protected set; }
        public Color NavyLabel { get; protected set; }
        public Color Track { get; protected set; }

        // GPS strip and health line.
        public Color GpsGood { get; protected set; }
        public Color GpsWarning { get; protected set; } = Rgb(0xF5C542);
        public Color GpsBad { get; protected set; } = Rgb(0xD63038);
        public Color GpsDarkText { get; protected set; } = Rgb(0x1D1E22);
        public Color HealthCalmText { get; protected set; } = Rgb(0xD5D9E0);
        public Color ThresholdMark { get; protected set; } = Color.FromArgb(0x5A, 0xFF, 0xFF, 0xFF);

        // Values and status. Cold is the temperature colour of a cold pack; Blue and Violet are
        // mode-only text tones.
        public Color Value { get; protected set; } = Color.White;
        public Color Green { get; protected set; } = Rgb(0x8BD45B);
        public Color Yellow { get; protected set; } = Rgb(0xF5C542);
        public Color Red { get; protected set; } = Rgb(0xFF6B6B);
        public Color Blue { get; protected set; } = Rgb(0x2F7CE8);
        public Color Violet { get; protected set; } = Rgb(0xA891FF);
        public Color Cold { get; protected set; } = Rgb(0x7DB8FF);

        // Mode cards. Mode colours never repeat a status colour (green, yellow, red stay for values).
        public Color ModeAuto { get; protected set; } = Rgb(0x8A5A2B);
        public Color ModeLoiter { get; protected set; } = Rgb(0x0B86A6);
        public Color ModeDanger { get; protected set; } = Rgb(0x9E1F2A);
        public Color ModeAltHoldTop { get; protected set; } = Rgb(0x8C6CFF);
        public Color ModeAltHoldBottom { get; protected set; } = Rgb(0x6345E0);

        // Greyed out (stale, disconnected, error).
        public Color InactiveCard { get; protected set; } = Rgb(0x30333C);
        public Color InactivePowerCard { get; protected set; } = Rgb(0x262931);
        public Color InactiveNavy { get; protected set; } = Rgb(0x262931);
        public Color InactiveValue { get; protected set; } = Rgb(0x7E838E);
        public Color InactiveLabel { get; protected set; } = Rgb(0x646973);

        // Derived from the base colours by Seal() unless a theme sets them itself.
        public Color Chrome { get; protected set; }
        public Color Teal { get; protected set; }
        public Color TealLabel { get; protected set; }
        public Color TealUnit { get; protected set; }
        public Color TealSeparator { get; protected set; }
        public Color SlateUnit { get; protected set; }
        public Color SlateSeparator { get; protected set; }
        public Color NavyUnit { get; protected set; }
        public Color HealthCalm { get; protected set; }
        public Color ModeRtl { get; protected set; }
        public Color ModeAltHold { get; protected set; }
        public Color ModeOther { get; protected set; }
        public Color InactiveSeparator { get; protected set; }

        protected Palette(string name) => Name = name;

        /// <summary>Opaque colour from 0xRRGGBB.</summary>
        protected static Color Rgb(int rgb) => Color.FromArgb((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);

        /// <summary>Fills every colour the theme left unset from the base colours. Runs once, from <see cref="Palettes"/>.</summary>
        internal void Seal()
        {
            Fill(c => Chrome = c, Chrome, Background);
            Color teal = Theme.Blend(TealTop, TealBottom, 0.5);
            Fill(c => Teal = c, Teal, teal);
            Fill(c => TealLabel = c, TealLabel, Theme.Blend(Color.White, Teal, LabelAlpha));
            Fill(c => TealUnit = c, TealUnit, Theme.Blend(Color.White, Teal, 0.78));
            Fill(c => TealSeparator = c, TealSeparator, Theme.Blend(Color.White, Teal, 0.16));
            Fill(c => SlateUnit = c, SlateUnit, Theme.Blend(Color.White, Slate, 0.78));
            Fill(c => SlateSeparator = c, SlateSeparator, Theme.Blend(Color.White, Slate, 0.07));
            Fill(c => NavyUnit = c, NavyUnit, Theme.Blend(Color.White, Navy, 0.78));
            Fill(c => HealthCalm = c, HealthCalm, Slate);
            Fill(c => ModeRtl = c, ModeRtl, Blue);
            Fill(c => ModeAltHold = c, ModeAltHold, Theme.Blend(ModeAltHoldTop, ModeAltHoldBottom, 0.5));
            Fill(c => ModeOther = c, ModeOther, Slate);
            Fill(c => InactiveSeparator = c, InactiveSeparator, Theme.Blend(Color.White, InactiveCard, 0.06));
        }

        private static void Fill(System.Action<Color> set, Color current, Color derived)
        {
            if (current.IsEmpty)
            {
                set(derived);
            }
        }
    }
}
```

### One theme (`Themes/Improved.cs`): only what differs

```csharp
namespace QuickData.Plugin
{
    /// <summary>The default theme: teal flight card on one family of dark navy cards.</summary>
    internal sealed class Improved : Palette
    {
        public Improved() : base("Improved")
        {
            Background = Rgb(0x1C1E24);
            TealTop = Rgb(0x167C8A);
            TealBottom = Rgb(0x10686F);
            Slate = Rgb(0x1D2C3D);
            SlateLabel = Rgb(0xB4BDC9);
            Navy = Rgb(0x1D2C3D);
            NavyLabel = Rgb(0xB4C1D0);
            Track = Rgb(0x131B27);
            GpsGood = Rgb(0x23753A);
            LabelAlpha = 0.88;
            ModeOther = Rgb(0x2A2D36);
        }
    }
}
```

### The list (`Themes/Palettes.cs`)

```csharp
namespace QuickData.Plugin
{
    /// <summary>
    /// The themes in the menu. To add one: write a <see cref="Palette"/> class in Themes/ and add it to
    /// <see cref="All"/>. The first one is the default.
    /// </summary>
    internal static class Palettes
    {
        /// <summary>Every theme, in menu order; the first is the default.</summary>
        internal static readonly Palette[] All = Sealed(new Improved(), new Graphite(), new NightOps(), new HighContrast(), new Ocean(), new WarmSand());

        /// <summary>The theme used when none is saved or the saved name is unknown.</summary>
        internal static Palette Default => All[0];

        /// <summary>The theme with this name (any letter case), or <see cref="Default"/>.</summary>
        internal static Palette Find(string? name)
        {
            foreach (Palette p in All)
            {
                if (string.Equals(p.Name, name?.Trim(), System.StringComparison.OrdinalIgnoreCase))
                {
                    return p;
                }
            }

            return Default;
        }

        private static Palette[] Sealed(params Palette[] palettes)
        {
            foreach (Palette p in palettes)
            {
                p.Seal();
            }

            return palettes;
        }
    }
}
```

### The facade (`Theme.cs`): drawing code keeps using `Theme.Background` etc.

```csharp
    internal static class Theme
    {
        /// <summary>The theme in use. Set on the UI thread only (the window's menu and settings load).</summary>
        internal static Palette Current { get; set; } = Palettes.Default;

        public static Color Background => Current.Background;
        public static Color Chrome => Current.Chrome;
        // ... one property per token, same names as Palette ...

        /// <summary>Text colour of a value on its card.</summary>
        public static Color ForTone(Tone tone) => tone switch
        {
            Tone.Good => Green,
            Tone.Warning => Yellow,
            Tone.Critical => Red,
            Tone.Info => Blue,
            Tone.Accent => Violet,
            Tone.Cold => Cold,
            Tone.Inactive => InactiveValue,
            _ => Value,
        };

        /// <summary>Colour of the battery temperature: a softer white when normal, otherwise the tone's colour.</summary>
        public static Color TempColor(Tone tone) => tone == Tone.Normal ? SlateUnit : ForTone(tone);

        /// <summary>Unit colour: the value's colour; beside a white value a softer white on that card.</summary>
        public static Color UnitFor(Tone tone, Color softWhite) => tone == Tone.Normal ? softWhite : ForTone(tone);

        internal static Color Blend(Color fg, Color bg, double alpha) => Color.FromArgb(
            (int)Math.Round((fg.R * alpha) + (bg.R * (1 - alpha))),
            (int)Math.Round((fg.G * alpha) + (bg.G * (1 - alpha))),
            (int)Math.Round((fg.B * alpha) + (bg.B * (1 - alpha))));
    }
```

### Choosing a theme at run time

Save only the theme's own key (`<Prefix>Theme`, the theme name as plain text; unknown or missing = default).
Apply it before the first paint. Switching must rebuild the cached static layer: the cache key holds the palette
reference, and the renderer drops colour-keyed brushes and pens.

```csharp
            var key = new StaticKey(w, h, l.Dpi, state.Link, mode?.Tone, title, pinned, hover, Theme.Current);
        /// <summary>The theme changed: the cached layer and the brushes (keyed by colour) are rebuilt on the next frame.</summary>
        internal void ThemeChanged()
        {
            foreach (SolidBrush b in _brushes.Values)
            {
                b.Dispose();
            }

            _brushes.Clear();
            _tempPen?.Dispose();
            _tempPen = null;
            _staticKey = null;
        }
```

```csharp
        /// <summary>Menu choice: the colour theme (saved in the plugin's own settings; the window repaints at once).</summary>
        internal void ChooseTheme(string name) => Guarded("theme", () =>
        {
            Palette palette = Palettes.Find(name);
            Theme.Current = palette;
            _options.ThemeName = palette.Name;
            QuickDataOptions.SaveChoice(_store, QuickDataOptions.KeyTheme, palette.Name);
            _persistSoon?.Invoke();
            BackColor = Theme.Background;
            _renderer.ThemeChanged();
            Invalidate();
            Log.Info("theme set to " + palette.Name);
        });
```

The menu is a fixed pool of items (WinForms keeps part of a disposed item's state, so items are not created per
opening). Slots at least as many as themes; a test checks that.

```csharp
        private void PrepareThemes()
        {
            for (int i = 0; i < _themeItems.Length; i++)
            {
                bool used = i < Palettes.All.Length;
                _themeItems[i].Visible = used;
                _themeItems[i].Text = used ? Palettes.All[i].Name : string.Empty;
                _themeItems[i].Checked = used && ReferenceEquals(Palettes.All[i], Theme.Current);
            }
        }

        private void OnTheme(object? sender, EventArgs e)
        {
            if (sender is ToolStripMenuItem { Tag: int i } && i < Palettes.All.Length)
            {
                Target?.ChooseTheme(Palettes.All[i].Name);
            }
        }
```

### Tests every theme must pass (`ThemeTests.cs`)

```csharp
        private static double Lum(Color c)
        {
            double Ch(int v)
            {
                double x = v / 255.0;
                return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4);
            }

            return (0.2126 * Ch(c.R)) + (0.7152 * Ch(c.G)) + (0.0722 * Ch(c.B));
        }

        private static double Contrast(Color a, Color b)
        {
            double x = Lum(a), y = Lum(b);
            return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
        }

        [Test]
        public void EveryThemeSetsEveryColour()
        {
            Assert.IsTrue(ColourProperties.Length > 40, "colour properties found by reflection");
            foreach (Palette p in Palettes.All)
            {
                foreach (PropertyInfo prop in ColourProperties)
                {
                    Assert.IsFalse(((Color)prop.GetValue(p)!).IsEmpty, p.Name + "." + prop.Name + " is not set");
                }
            }
        }

        [Test]
        public void Labels_AreReadable_OnTheirCards()
        {
            foreach (Palette p in Palettes.All)
            {
                Assert.IsTrue(Contrast(p.TealLabel, p.Teal) >= 4.5, p.Name + " flight labels " + Contrast(p.TealLabel, p.Teal).ToString("0.0", CultureInfo.InvariantCulture));
                Assert.IsTrue(Contrast(Color.White, p.Teal) >= 4.5, p.Name + " flight values");
                Assert.IsTrue(Contrast(p.SlateLabel, p.Slate) >= 4.5, p.Name + " power labels");
                Assert.IsTrue(Contrast(p.NavyLabel, p.Navy) >= 4.5, p.Name + " battery labels");
                Assert.IsTrue(Contrast(Color.White, p.Navy) >= 4.5, p.Name + " battery values");
                Assert.IsTrue(Contrast(Color.White, p.GpsGood) >= 4.5, p.Name + " GPS 3D strip");
                Assert.IsTrue(Contrast(p.HealthCalmText, p.HealthCalm) >= 4.5, p.Name + " GPS health line");
                foreach (Color status in new[] { p.Green, p.Yellow, p.Red, p.Cold })
                {
                    Assert.IsTrue(Contrast(status, p.Slate) >= 4.5, p.Name + " status colour on the power card");
                    Assert.IsTrue(Contrast(status, p.Navy) >= 4.5, p.Name + " status colour on the battery card");
                }
            }
        }

        [Test]
        public void ModeCards_HoldTheirWhiteText_AndNeverRepeatAStatusColour()
        {
            foreach (Palette p in Palettes.All)
            {
                Color[] modes = { p.ModeAuto, p.ModeLoiter, p.ModeDanger, p.ModeRtl, p.ModeAltHoldTop, p.ModeAltHoldBottom, p.ModeAltHold, p.ModeOther };
                foreach (Color m in modes)
                {
                    Assert.IsTrue(Contrast(Color.White, m) >= 3.0, p.Name + " mode text on " + m); // 22 px bold: large text
                    foreach (Color status in new[] { p.Green, p.Yellow, p.Red })
                    {
                        int distance = Math.Abs(m.R - status.R) + Math.Abs(m.G - status.G) + Math.Abs(m.B - status.B);
                        Assert.IsTrue(distance > 120, p.Name + " mode colour " + m + " too close to a status colour " + status);
                    }
                }
            }
        }
```

Also test: names unique and fit the menu slots, `Find` is case-insensitive and falls back to the default, a
saved theme is used at start and an unknown one is not, a click saves only its own key, a switch repaints with
the same renderer instance (probe a background pixel before and after).

## 5. Layout and type

Everything is computed from one layout object (`WindowLayout`) at 96 DPI and scaled by the monitor scale.
The window may grow; text never grows with it (text size = DPI scale only). Minimum size = the design size.

| Item | 96 DPI | Item | 96 DPI |
|---|---|---|---|
| Design width | 134 px | Window pad / gap | 6 / 6 px |
| Title bar | 20 px | Footer | 18 px |
| Value row (value over label) | 56 px | Card padding Y / X | 2 / 8 px |
| Bar card (header, bar, sub line) | 62 px | Extra line in a bar card | 18 px |
| Mode card | 56 px | Status strip / health line | 30 / 22 px |
| Card corner radius | 7 px | Link dot | 6 px |

Font: Segoe UI, bold. Value 18, unit 10, label 9.5 (UPPERCASE), time 17, mode 18, bar value 15.5, bar sub
line 12.5 / 11, status strip 13.5, health line 10.5, title bar 11, footer 9.5 (px at 96 DPI). Measure text
once per shape (digits as `0`), shrink to fit in 0.5 px steps down to 9 px, never wrap.

## 6. Components

- **Top bar:** link dot (green live / yellow stale / red lost), ⋯ menu button, pin (always on top), ✕.
  No title text. Left-click on ⋯ opens the menu; right-click anywhere also does where Windows allows it.
  Dragging the bar moves the window; it must not maximize (swallow double-click and snap).
- **Value row:** value right-aligned with its unit, label under it, all right-aligned; separator lines between rows.
- **Bar card:** label left, value right; a rounded track with a fill coloured by the same tone as its value;
  an optional tick for a threshold.
- **Mode card:** one flat colour per mode family (an accent family may use a two-colour gradient); white text.
- **Status strip:** the whole strip takes the status colour; dark text on yellow, white on the others.
- **Footer:** vehicle id left, update rate or "No data 12 s" right; confirmations ("Pack reset") in green for a few seconds.
- **States:** live (full colour), stale (values stay, everything grey), lost / never connected (grey, footer says so).
  Each component is previewed in all three before a design is approved.

## 7. Icons

Drawn with GDI shapes on a 16-unit grid (24 wide for combined icons) scaled by the DPI: no image files.
Stroke about 1.5 units with round caps, anti-aliased, outline icons in the value's colour, one reused pen
(rebuilt only when its colour or width changes) and cached brushes. Put an icon where the row is empty
(the left side of a right-aligned value), never a separate line. Example: the battery + thermometer
(snowflake when cold) in the Batt row:

```csharp
            Color c = Theme.TempColor(temp.Tone);
            float s = l.ValueFontPx * 0.85f;      // icon height
            float k = s / 16f;                    // icon drawn on a 24 x 16 grid
            float x0 = row.X + l.CardPadX;
            float y0 = row.Y + ((row.Height - s) / 2f);
            Pen pen = TempPen(c, Math.Max(1f, 1.5f * k));
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float width;
            if (temp.IsCold)
            {
                // snowflake: three crossing lines
                g.DrawLine(pen, x0 + (8 * k), y0 + (1.5f * k), x0 + (8 * k), y0 + (14.5f * k));
                g.DrawLine(pen, x0 + (2.4f * k), y0 + (4.7f * k), x0 + (13.6f * k), y0 + (11.3f * k));
                g.DrawLine(pen, x0 + (2.4f * k), y0 + (11.3f * k), x0 + (13.6f * k), y0 + (4.7f * k));
                width = 16 * k;
            }
            else
            {
                // battery outline with its terminal, and a thermometer beside it
                g.DrawRectangle(pen, x0 + k, y0 + (5 * k), 15 * k, 9 * k);
                g.FillRectangle(Brush(c), x0 + (16.5f * k), y0 + (8 * k), 1.8f * k, 3 * k);
                g.DrawLine(pen, x0 + (21 * k), y0 + (2 * k), x0 + (21 * k), y0 + (10 * k));
                g.FillEllipse(Brush(c), x0 + (19.1f * k), y0 + (10.1f * k), 3.8f * k, 3.8f * k);
                width = 24 * k;
            }
```

## 8. Behaviour rules

- **Menu:** the visible ⋯ button is the reliable way in (right-click fails on some PCs). A choice writes only its own
  key, never the whole settings file, and applies at once. Ticks show the current choice; a value typed in the
  settings file appears as an extra ticked line.
- **Settings:** the plugin's own file only; every key prefixed with the plugin's name; invalid values are ignored
  (defaults), a warning/critical pair in the wrong order falls back to both defaults.
- **Stale and lost:** keep the last values greyed; never show dashes for data that existed.
- **Uncertain values:** say so in the text (`≤0°`, an `OVER 327 A` tag) instead of guessing; log the raw value once
  when something odd begins, so the cause can be found later.
- **Show / hide with hysteresis:** show above one threshold, hide after staying below a lower one for a few seconds.
- **Smoothing:** safety numbers fall fast and recover slowly (bad news fast, good news slow; a big step for the worse
  is shown at once); numbers the pilot steers by are fast both ways. Reset filters on disarm, new battery, link
  loss, data gaps and a clock that goes back.
- **Thresholds:** colour by the shown (rounded) value, inclusive at the limit.

## 9. Rendering lessons

- Cache the static layer (cards, labels, separators) in an opaque `Format32bppRgb` bitmap; draw values per frame, only in
  the rows that changed (`Invalidation.Dirty`); a partial repaint must equal a full repaint pixel for pixel (test it).
- ClearType text drawn into a cached bitmap on Windows blends against black and leaves a dark rim on light backgrounds:
  draw labels on light cards per frame. Dark cards may keep cached labels.
- Mono (the Linux test renderer): use `DrawImage` with explicit source and destination rectangles;
  `TextRenderer.DrawText` with a back colour misbehaves; the Linux renderer has no ClearType, so such bugs
  only show on the owner's photos: ask for a zoomed photo.
- Test DPI 1.0 / 1.5 / 2.0 and the stale / lost states; write preview PNGs of every theme and key state.

## 10. Checklists

**New plugin window**
1. Core library with no WinForms; the window only draws `ViewState`.
2. `WindowLayout` with the base sizes above; one place for fonts.
3. `Palette` + `Palettes` + `Theme` (section 4) with at least the default theme; `<Prefix>Theme` setting; menu "Theme".
4. Status colours only for values; grey for stale; `--` for unknown.
5. ⋯ button, pin, ✕; no maximize; a menu choice writes only its key.
6. Previews of all themes and states, approved before building.
7. Theme tests (completeness, contrast, mode colours) green.

**New theme**
1. One class in `Themes/`; set only what differs; pick green / yellow / red for the card colours it sits on.
2. Add one line to `Palettes.All`; check the menu slot count.
3. Run the theme tests; write the preview PNG and look at all three states.
4. Add the theme to the README, the tokens table (add a column to the table by hand) and the Russian guide.
