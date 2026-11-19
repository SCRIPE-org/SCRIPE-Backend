using Identity.Domain.Entities;
using Identity.Domain.Enums;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Vibrant Starter-tier login marketplace theme definitions.
/// </summary>
public static partial class LoginThemeSeeder
{
    private static void AddStarterVibrantThemes(
        List<LoginTheme> themes,
        ref int order,
        DateTime now
    )
    {
        themes.AddRange([
            // ═══════════════════════════════════════════════════════════
            // STARTER TIER — Edition-gated, Level 1 (6 themes)
            // ═══════════════════════════════════════════════════════════

            // #7 — Ocean Breeze
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Ocean Breeze",
                    Slug = "ocean-breeze",
                    Desc = "Cool cyan waves with a breezy, optimistic feel.",
                    LongDesc =
                        "Ocean Breeze captures the tranquility of coastal waters with refreshing cyan tones and soft gradients. Poppins typography adds a friendly, approachable voice.",
                    Category = "creative",
                    Accent = "#0891b2",
                    Tags = "[\"ocean\",\"cyan\",\"creative\",\"gradient\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 1,
                    IsNew = true,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "split-left",
                    Headline = "Dive Back In",
                    Subtitle = "Your workspace awaits",
                    ThemeMode = "split",
                    Primary = "#0891b2",
                    Secondary = "#0e7490",
                    Background = "#ecfeff",
                    Surface = "#ffffff",
                    Text = "#164e63",
                    Muted = "#67e8f9",
                    Border = "#a5f3fc",
                    Error = "#ef4444",
                    Success = "#22c55e",
                    DarkPrimary = "#22d3ee",
                    DarkSecondary = "#06b6d4",
                    DarkBackground = "#0c1e2b",
                    DarkSurface = "#164e63",
                    DarkText = "#ecfeff",
                    DarkMuted = "#67e8f9",
                    DarkBorder = "#155e75",
                    FontFamily = "Poppins",
                    FontFamilyAr = "Cairo",
                    HeadingSize = 30,
                    BodySize = 14,
                    HeadingWeight = 600,
                    BorderRadius = 14,
                    BtnRadius = 10,
                    FormWidth = 400,
                    CardPadding = 32,
                    ElementGap = 16,
                    InputHeight = 46,
                    BtnSize = "md",
                    BgType = "gradient",
                    BgGradientFrom = "#ecfeff",
                    BgGradientTo = "#cffafe",
                    BgGradientDirection = "180deg",
                    ForgotPassword = new(
                        "centered",
                        "Lost at Sea?",
                        "We'll send a rescue link to your inbox"
                    ),
                    ResetPassword = new(
                        "centered",
                        "Set Your Anchor",
                        "Choose a strong new password"
                    ),
                }
            ),
            // #8 — Sunset Glow
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Sunset Glow",
                    Slug = "sunset-glow",
                    Desc = "Warm orange-to-pink gradient with a vibrant, energetic feel.",
                    LongDesc =
                        "Sunset Glow ignites your login page with a warm orange-to-pink palette. The Raleway typeface adds elegance while bold gradients create visual excitement.",
                    Category = "creative",
                    Accent = "#ea580c",
                    Tags = "[\"sunset\",\"orange\",\"warm\",\"gradient\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 1,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "split-right",
                    Headline = "Welcome Back",
                    Subtitle = "Continue where you left off",
                    ThemeMode = "split",
                    Primary = "#ea580c",
                    Secondary = "#dc2626",
                    Background = "#fff7ed",
                    Surface = "#ffffff",
                    Text = "#431407",
                    Muted = "#a8a29e",
                    Border = "#fed7aa",
                    Error = "#dc2626",
                    Success = "#16a34a",
                    DarkPrimary = "#fb923c",
                    DarkSecondary = "#f97316",
                    DarkBackground = "#1c1210",
                    DarkSurface = "#2d1f1a",
                    DarkText = "#fff7ed",
                    DarkMuted = "#d6d3d1",
                    DarkBorder = "#44403c",
                    FontFamily = "Raleway",
                    FontFamilyAr = "El Messiri",
                    HeadingSize = 30,
                    BodySize = 14,
                    HeadingWeight = 700,
                    BorderRadius = 16,
                    BtnRadius = 12,
                    FormWidth = 400,
                    CardPadding = 32,
                    ElementGap = 16,
                    InputHeight = 46,
                    BtnSize = "md",
                    BgType = "gradient",
                    BgGradientFrom = "#fff7ed",
                    BgGradientTo = "#fef2f2",
                    BgGradientDirection = "135deg",
                    ForgotPassword = new(
                        "centered",
                        "Need a Reset?",
                        "Enter your email to get back on track"
                    ),
                    ResetPassword = new("centered", "Fresh Start", "Create your new password"),
                }
            ),
            // #9 — Indigo Nights
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Indigo Nights",
                    Slug = "indigo-nights",
                    Desc = "Deep indigo with electric violet accents — moody and modern.",
                    LongDesc =
                        "Indigo Nights wraps your login in deep purple darkness with electric violet highlights. Space Grotesk typography brings a futuristic edge to every element.",
                    Category = "dark",
                    Accent = "#4f46e5",
                    Tags = "[\"indigo\",\"dark\",\"violet\",\"futuristic\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 1,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "centered",
                    Headline = "Enter the Void",
                    Subtitle = "Authenticate to continue",
                    ThemeMode = "unified",
                    Primary = "#6366f1",
                    Secondary = "#4f46e5",
                    Background = "#1e1b4b",
                    Surface = "#312e81",
                    Text = "#e0e7ff",
                    Muted = "#a5b4fc",
                    Border = "#4338ca",
                    Error = "#f87171",
                    Success = "#4ade80",
                    DarkPrimary = "#818cf8",
                    DarkSecondary = "#6366f1",
                    DarkBackground = "#0f0d2e",
                    DarkSurface = "#1e1b4b",
                    DarkText = "#e0e7ff",
                    DarkMuted = "#a5b4fc",
                    DarkBorder = "#3730a3",
                    FontFamily = "Space Grotesk",
                    FontFamilyAr = "IBM Plex Sans Arabic",
                    HeadingSize = 32,
                    BodySize = 14,
                    HeadingWeight = 700,
                    BorderRadius = 12,
                    BtnRadius = 8,
                    FormWidth = 400,
                    CardPadding = 36,
                    ElementGap = 16,
                    InputHeight = 46,
                    BtnSize = "lg",
                    BgType = "gradient",
                    BgGradientFrom = "#1e1b4b",
                    BgGradientTo = "#312e81",
                    BgGradientDirection = "180deg",
                    ForgotPassword = new(
                        "centered",
                        "Lost in the Stars?",
                        "We'll beam a reset link your way"
                    ),
                    ResetPassword = new(
                        "centered",
                        "New Access Code",
                        "Set your new authentication credential"
                    ),
                }
            ),
        ]);
    }
}
