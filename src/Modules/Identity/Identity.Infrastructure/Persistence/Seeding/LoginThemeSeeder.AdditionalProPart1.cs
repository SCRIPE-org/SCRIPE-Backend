using Identity.Domain.Entities;
using Identity.Domain.Enums;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Additional Pro-tier login marketplace theme definitions (part 1).
/// </summary>
public static partial class LoginThemeSeeder
{
    private static void AddAdditionalProPart1(List<LoginTheme> themes, ref int order, DateTime now)
    {
        themes.AddRange(
            [
            // ═══════════════════════════════════════════════════════════
            // ADDITIONAL PROFESSIONAL TIER (6 more = 10 total)
            // ═══════════════════════════════════════════════════════════

            // #29 — Copper Forge
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Copper Forge",
                    Slug = "copper-forge",
                    Desc = "Warm copper accents on dark steel — industrial elegance.",
                    LongDesc =
                        "Copper Forge combines the warmth of brushed copper with dark steel backgrounds. Manrope typography provides modern clarity against rich metallic tones.",
                    Category = "corporate",
                    Accent = "#c2410c",
                    Industry = "manufacturing",
                    Tags = "[\"copper\",\"industrial\",\"metallic\",\"forge\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 2,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "split-right",
                    Headline = "Forge Ahead",
                    Subtitle = "Authenticate to access your tools",
                    ThemeMode = "split",
                    Primary = "#ea580c",
                    Secondary = "#c2410c",
                    Background = "#1c1917",
                    Surface = "#292524",
                    Text = "#fafaf9",
                    Muted = "#a8a29e",
                    Border = "#44403c",
                    Error = "#f87171",
                    Success = "#4ade80",
                    DarkPrimary = "#fb923c",
                    DarkSecondary = "#f97316",
                    DarkBackground = "#0c0a09",
                    DarkSurface = "#1c1917",
                    DarkText = "#fafaf9",
                    DarkMuted = "#a8a29e",
                    DarkBorder = "#292524",
                    FontFamily = "Manrope",
                    FontFamilyAr = "Noto Kufi Arabic",
                    HeadingSize = 30,
                    BodySize = 14,
                    HeadingWeight = 700,
                    BorderRadius = 6,
                    BtnRadius = 4,
                    FormWidth = 420,
                    CardPadding = 36,
                    ElementGap = 16,
                    InputHeight = 46,
                    BtnSize = "lg",
                    ForgotPassword = new(
                        "centered",
                        "Lost Your Key?",
                        "Enter your email to reforge your access"
                    ),
                    ResetPassword = new("centered", "Reforge", "Hammer out a new strong password"),
                }
            ),
            // #30 — Cosmic Purple
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Cosmic Purple",
                    Slug = "cosmic-purple",
                    Desc = "Deep space purple with stardust accents — otherworldly.",
                    LongDesc =
                        "Cosmic Purple takes your login to the stars with deep violet backgrounds, shimmering purple gradients, and the modern Urbanist typeface. An experience that feels out of this world.",
                    Category = "creative",
                    Accent = "#7e22ce",
                    Tags = "[\"cosmic\",\"purple\",\"space\",\"stardust\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 2,
                    IsNew = true,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "centered",
                    Headline = "Beyond the Stars",
                    Subtitle = "Authenticate for liftoff",
                    ThemeMode = "unified",
                    Primary = "#a855f7",
                    Secondary = "#7e22ce",
                    Background = "#2e1065",
                    Surface = "#3b0764",
                    Text = "#faf5ff",
                    Muted = "#d8b4fe",
                    Border = "#581c87",
                    Error = "#f87171",
                    Success = "#4ade80",
                    DarkPrimary = "#c084fc",
                    DarkSecondary = "#a855f7",
                    DarkBackground = "#150530",
                    DarkSurface = "#2e1065",
                    DarkText = "#faf5ff",
                    DarkMuted = "#d8b4fe",
                    DarkBorder = "#4c1d95",
                    FontFamily = "Urbanist",
                    FontFamilyAr = "IBM Plex Sans Arabic",
                    HeadingSize = 34,
                    BodySize = 14,
                    HeadingWeight = 800,
                    BorderRadius = 16,
                    BtnRadius = 12,
                    FormWidth = 400,
                    CardPadding = 36,
                    ElementGap = 18,
                    InputHeight = 48,
                    BtnSize = "lg",
                    BgType = "gradient",
                    BgGradientFrom = "#2e1065",
                    BgGradientTo = "#581c87",
                    BgGradientDirection = "180deg",
                    ForgotPassword = new(
                        "centered",
                        "Lost in Space?",
                        "Enter your coordinates to find your way back"
                    ),
                    ResetPassword = new(
                        "centered",
                        "Relaunch",
                        "Set new launch codes for your account"
                    ),
                }
            ),
            // #31 — Sage & Stone
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Sage & Stone",
                    Slug = "sage-and-stone",
                    Desc = "Muted sage green with warm stone neutrals — grounded and calm.",
                    LongDesc =
                        "Sage & Stone pairs soft sage greens with warm stone grays for a login that feels organic and grounded. The Newsreader typeface adds editorial warmth.",
                    Category = "nature",
                    Accent = "#65a30d",
                    Tags = "[\"sage\",\"stone\",\"natural\",\"grounded\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 2,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "split-right",
                    Headline = "Ground Yourself",
                    Subtitle = "Sign in to find your center",
                    ThemeMode = "split",
                    Primary = "#65a30d",
                    Secondary = "#4d7c0f",
                    Background = "#fefdf5",
                    Surface = "#ffffff",
                    Text = "#292524",
                    Muted = "#78716c",
                    Border = "#d6d3d1",
                    Error = "#dc2626",
                    Success = "#16a34a",
                    DarkPrimary = "#a3e635",
                    DarkSecondary = "#84cc16",
                    DarkBackground = "#1a1a14",
                    DarkSurface = "#292920",
                    DarkText = "#fafaf5",
                    DarkMuted = "#a8a29e",
                    DarkBorder = "#44403c",
                    FontFamily = "Newsreader",
                    FontFamilyAr = "Amiri",
                    HeadingSize = 28,
                    BodySize = 15,
                    HeadingWeight = 600,
                    BorderRadius = 8,
                    BtnRadius = 6,
                    FormWidth = 400,
                    CardPadding = 32,
                    ElementGap = 16,
                    InputHeight = 44,
                    BtnSize = "md",
                    ForgotPassword = new(
                        "centered",
                        "Find Your Path",
                        "Enter your email for a gentle nudge back"
                    ),
                    ResetPassword = new("centered", "Plant New Roots", "Set a strong new password"),
                }
            ),
            ]
        );
    }
}
