using Identity.Domain.Entities;
using Identity.Domain.Enums;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Core Pro-tier login marketplace theme definitions (part 1).
/// </summary>
public static partial class LoginThemeSeeder
{
    private static void AddProThemesPart1(List<LoginTheme> themes, ref int order, DateTime now)
    {
        themes.AddRange(
            [
            // ═══════════════════════════════════════════════════════════
            // PROFESSIONAL TIER — Edition-gated, Level 2 (4 themes)
            // ═══════════════════════════════════════════════════════════

            // #13 — Neon Pulse
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Neon Pulse",
                    Slug = "neon-pulse",
                    Desc = "Electric violet-to-cyan gradient with cyberpunk energy.",
                    LongDesc =
                        "Neon Pulse electrifies your login with a violet-to-cyan gradient and plasma-like glow effects. Sora typography provides clean readability against vivid backgrounds.",
                    Category = "creative",
                    Accent = "#8b5cf6",
                    Tags = "[\"neon\",\"cyberpunk\",\"gradient\",\"electric\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 2,
                    IsFeatured = true,
                    IsNew = true,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "centered",
                    Headline = "Jack In",
                    Subtitle = "Initialize your session",
                    ThemeMode = "unified",
                    Primary = "#8b5cf6",
                    Secondary = "#06b6d4",
                    Background = "#0f0a1a",
                    Surface = "#1a1033",
                    Text = "#f5f3ff",
                    Muted = "#c4b5fd",
                    Border = "#4c1d95",
                    Error = "#f87171",
                    Success = "#4ade80",
                    DarkPrimary = "#a78bfa",
                    DarkSecondary = "#22d3ee",
                    DarkBackground = "#050210",
                    DarkSurface = "#0f0a1a",
                    DarkText = "#f5f3ff",
                    DarkMuted = "#c4b5fd",
                    DarkBorder = "#3b0764",
                    FontFamily = "Sora",
                    FontFamilyAr = "IBM Plex Sans Arabic",
                    HeadingSize = 34,
                    BodySize = 14,
                    HeadingWeight = 800,
                    BorderRadius = 14,
                    BtnRadius = 10,
                    FormWidth = 420,
                    CardPadding = 36,
                    ElementGap = 18,
                    InputHeight = 48,
                    BtnSize = "lg",
                    BgType = "gradient",
                    BgGradientFrom = "#1e1b4b",
                    BgGradientTo = "#0c4a6e",
                    BgGradientDirection = "135deg",
                    ForgotPassword = new(
                        "centered",
                        "Signal Lost?",
                        "Transmit your email for a recovery beacon"
                    ),
                    ResetPassword = new(
                        "centered",
                        "Rekey Access",
                        "Establish new authentication credentials"
                    ),
                }
            ),
            // #14 — Executive Gold
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Executive Gold",
                    Slug = "executive-gold",
                    Desc = "Refined gold-and-navy with executive-level sophistication.",
                    LongDesc =
                        "Executive Gold exudes authority with rich gold accents against deep navy. Cormorant Garamond headings and generous spacing convey premium quality for C-suite platforms.",
                    Category = "corporate",
                    Accent = "#d97706",
                    Industry = "finance",
                    Tags = "[\"gold\",\"executive\",\"luxury\",\"corporate\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 2,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "split-right",
                    Headline = "Executive Access",
                    Subtitle = "Secure login for authorized personnel",
                    ThemeMode = "split",
                    Primary = "#d97706",
                    Secondary = "#b45309",
                    Background = "#fefce8",
                    Surface = "#ffffff",
                    Text = "#1c1917",
                    Muted = "#78716c",
                    Border = "#d6d3d1",
                    Error = "#dc2626",
                    Success = "#15803d",
                    DarkPrimary = "#fbbf24",
                    DarkSecondary = "#f59e0b",
                    DarkBackground = "#1a1510",
                    DarkSurface = "#292118",
                    DarkText = "#fefce8",
                    DarkMuted = "#d6d3d1",
                    DarkBorder = "#44403c",
                    FontFamily = "Source Sans Pro",
                    FontFamilyAr = "Amiri",
                    HeadingFont = "Cormorant Garamond",
                    HeadingSize = 34,
                    BodySize = 15,
                    HeadingWeight = 700,
                    BodyWeight = 400,
                    BorderRadius = 4,
                    BtnRadius = 2,
                    FormWidth = 440,
                    CardPadding = 40,
                    ElementGap = 18,
                    InputHeight = 48,
                    BtnSize = "lg",
                    ForgotPassword = new(
                        "centered",
                        "Account Recovery",
                        "Enter your corporate email for credential reset"
                    ),
                    ResetPassword = new(
                        "centered",
                        "Update Credentials",
                        "Set a new password following security policy"
                    ),
                }
            ),
            ]
        );
    }
}
