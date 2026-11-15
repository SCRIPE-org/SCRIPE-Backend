using Identity.Domain.Entities;
using Identity.Domain.Enums;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Additional Pro-tier login marketplace theme definitions (part 2).
/// </summary>
public static partial class LoginThemeSeeder
{
    private static void AddAdditionalProPart2(List<LoginTheme> themes, ref int order, DateTime now)
    {
        themes.AddRange(
            [
            // #32 — Matrix Code
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Matrix Code",
                    Slug = "matrix-code",
                    Desc = "Classic terminal green on black — retro hacker aesthetics.",
                    LongDesc =
                        "Matrix Code channels 90s hacker culture with phosphor-green text on pure black. Fira Code monospace typography completes the retro-futuristic aesthetic.",
                    Category = "dark",
                    Accent = "#22c55e",
                    Tags = "[\"matrix\",\"hacker\",\"terminal\",\"retro\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 2,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "centered",
                    Headline = "Follow the White Rabbit",
                    Subtitle = "Enter the system",
                    ThemeMode = "unified",
                    Primary = "#22c55e",
                    Secondary = "#16a34a",
                    Background = "#000000",
                    Surface = "#0a0a0a",
                    Text = "#22c55e",
                    Muted = "#166534",
                    Border = "#14532d",
                    Error = "#ef4444",
                    Success = "#22c55e",
                    DarkPrimary = "#4ade80",
                    DarkSecondary = "#22c55e",
                    DarkBackground = "#000000",
                    DarkSurface = "#050505",
                    DarkText = "#4ade80",
                    DarkMuted = "#166534",
                    DarkBorder = "#14532d",
                    FontFamily = "Fira Code",
                    FontFamilyAr = "Cairo",
                    HeadingSize = 24,
                    BodySize = 13,
                    HeadingWeight = 700,
                    BorderRadius = 0,
                    BtnRadius = 0,
                    FormWidth = 420,
                    CardPadding = 32,
                    ElementGap = 14,
                    InputHeight = 42,
                    BtnSize = "md",
                    ForgotPassword = new(
                        "centered",
                        "Memory Leak?",
                        "// input email to receive reset token"
                    ),
                    ResetPassword = new(
                        "centered",
                        "Reboot Identity",
                        "// set new access credentials"
                    ),
                }
            ),
            // #33 — Ivory Tower
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Ivory Tower",
                    Slug = "ivory-tower",
                    Desc = "Warm ivory backgrounds with deep navy text — academic elegance.",
                    LongDesc =
                        "Ivory Tower brings academic prestige with warm ivory tones, deep navy accents, and the classic Spectral typeface. Designed for universities, research institutions, and think tanks.",
                    Category = "corporate",
                    Accent = "#1e3a5f",
                    Industry = "education",
                    Tags = "[\"ivory\",\"academic\",\"navy\",\"classic\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 2,
                    HasDark = true,
                    HasA11y = true,
                },
                new ThemeDesign
                {
                    Layout = "split-left",
                    Headline = "Halls of Knowledge",
                    Subtitle = "Sign in to your academic portal",
                    ThemeMode = "split",
                    Primary = "#1e3a5f",
                    Secondary = "#1e40af",
                    Background = "#faf8f5",
                    Surface = "#ffffff",
                    Text = "#1c1917",
                    Muted = "#78716c",
                    Border = "#d6d3d1",
                    Error = "#dc2626",
                    Success = "#16a34a",
                    DarkPrimary = "#93c5fd",
                    DarkSecondary = "#60a5fa",
                    DarkBackground = "#0c1929",
                    DarkSurface = "#162d4a",
                    DarkText = "#f5f0eb",
                    DarkMuted = "#94a3b8",
                    DarkBorder = "#1e3a5f",
                    FontFamily = "Source Sans Pro",
                    FontFamilyAr = "Noto Kufi Arabic",
                    HeadingFont = "Spectral",
                    HeadingSize = 30,
                    BodySize = 15,
                    HeadingWeight = 600,
                    BodyWeight = 400,
                    BorderRadius = 6,
                    BtnRadius = 4,
                    FormWidth = 420,
                    CardPadding = 36,
                    ElementGap = 16,
                    InputHeight = 46,
                    BtnSize = "md",
                    ForgotPassword = new(
                        "centered",
                        "Forgot Credentials?",
                        "Enter your institutional email"
                    ),
                    ResetPassword = new(
                        "centered",
                        "Reset Credentials",
                        "Create a new secure password"
                    ),
                }
            ),
            // #34 — Coral Sunset
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Coral Sunset",
                    Slug = "coral-sunset",
                    Desc = "Vibrant coral-pink with peach undertones — warm and inviting.",
                    LongDesc =
                        "Coral Sunset captures golden-hour warmth with vivid coral accents and soft peach backgrounds. The rounded Varela Round typeface adds friendly approachability.",
                    Category = "creative",
                    Accent = "#f43f5e",
                    Tags = "[\"coral\",\"sunset\",\"warm\",\"vibrant\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 2,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "split-right",
                    Headline = "Golden Hour",
                    Subtitle = "Sign in to brighten your day",
                    ThemeMode = "split",
                    Primary = "#f43f5e",
                    Secondary = "#e11d48",
                    Background = "#fff1f2",
                    Surface = "#ffffff",
                    Text = "#1c1917",
                    Muted = "#a8a29e",
                    Border = "#fecdd3",
                    Error = "#dc2626",
                    Success = "#16a34a",
                    DarkPrimary = "#fb7185",
                    DarkSecondary = "#f43f5e",
                    DarkBackground = "#1a0a0e",
                    DarkSurface = "#2d1520",
                    DarkText = "#fff1f2",
                    DarkMuted = "#fda4af",
                    DarkBorder = "#4c0519",
                    FontFamily = "Varela Round",
                    FontFamilyAr = "Almarai",
                    HeadingSize = 30,
                    BodySize = 14,
                    HeadingWeight = 700,
                    BorderRadius = 18,
                    BtnRadius = 14,
                    FormWidth = 400,
                    CardPadding = 32,
                    ElementGap = 16,
                    InputHeight = 46,
                    BtnSize = "md",
                    BgType = "gradient",
                    BgGradientFrom = "#fff1f2",
                    BgGradientTo = "#fef3c7",
                    BgGradientDirection = "135deg",
                    ForgotPassword = new(
                        "centered",
                        "Catch the Sun",
                        "Enter your email for a recovery link"
                    ),
                    ResetPassword = new(
                        "centered",
                        "New Horizon",
                        "Set a fresh password to continue"
                    ),
                }
            ),
            ]
        );
    }
}
