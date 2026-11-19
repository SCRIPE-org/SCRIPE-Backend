using Identity.Domain.Entities;
using Identity.Domain.Enums;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Core Enterprise-tier login marketplace theme definitions.
/// </summary>
public static partial class LoginThemeSeeder
{
    private static void AddEnterpriseCoreThemes(
        List<LoginTheme> themes,
        ref int order,
        DateTime now
    )
    {
        themes.AddRange([
            // ═══════════════════════════════════════════════════════════
            // ENTERPRISE TIER — Edition-gated, Level 3 (2 themes)
            // ═══════════════════════════════════════════════════════════

            // #17 — Government Secure
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Government Secure",
                    Slug = "government-secure",
                    Desc = "Institutional navy-and-gray with highest accessibility compliance.",
                    LongDesc =
                        "Government Secure is designed for public sector environments with strict WCAG AAA compliance, high-contrast navy tones, and Source Sans Pro for maximum legibility. Meets government digital standards.",
                    Category = "corporate",
                    Accent = "#1e3a5f",
                    Industry = "government",
                    Tags = "[\"government\",\"accessible\",\"high-contrast\",\"institutional\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 3,
                    HasDark = true,
                    HasA11y = true,
                },
                new ThemeDesign
                {
                    Layout = "centered",
                    Headline = "Secure Government Portal",
                    Subtitle = "Authorized access only",
                    ThemeMode = "unified",
                    Primary = "#1e3a5f",
                    Secondary = "#1e40af",
                    Background = "#ffffff",
                    Surface = "#f1f5f9",
                    Text = "#0f172a",
                    Muted = "#475569",
                    Border = "#cbd5e1",
                    Error = "#dc2626",
                    Success = "#16a34a",
                    DarkPrimary = "#60a5fa",
                    DarkSecondary = "#3b82f6",
                    DarkBackground = "#0c1929",
                    DarkSurface = "#162d4a",
                    DarkText = "#e2e8f0",
                    DarkMuted = "#94a3b8",
                    DarkBorder = "#1e3a5f",
                    FontFamily = "Source Sans Pro",
                    FontFamilyAr = "Noto Kufi Arabic",
                    HeadingSize = 28,
                    BodySize = 15,
                    HeadingWeight = 700,
                    BodyWeight = 400,
                    BorderRadius = 6,
                    BtnRadius = 4,
                    FormWidth = 420,
                    CardPadding = 36,
                    ElementGap = 18,
                    InputHeight = 48,
                    BtnSize = "lg",
                    ForgotPassword = new(
                        "centered",
                        "Password Recovery",
                        "Enter your registered government email"
                    ),
                    ResetPassword = new(
                        "centered",
                        "Reset Password",
                        "New password must meet security requirements"
                    ),
                }
            ),
            // #18 — Healthcare Plus
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Healthcare Plus",
                    Slug = "healthcare-plus",
                    Desc = "Calming teal-and-white designed for medical and health platforms.",
                    LongDesc =
                        "Healthcare Plus provides a clean, calming login experience optimized for medical environments. Teal accents convey trust and professionalism while Figtree typography ensures excellent readability for all users.",
                    Category = "corporate",
                    Accent = "#0d9488",
                    Industry = "healthcare",
                    Tags = "[\"healthcare\",\"medical\",\"teal\",\"trust\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 3,
                    HasDark = true,
                    HasA11y = true,
                },
                new ThemeDesign
                {
                    Layout = "split-right",
                    Headline = "Patient Portal",
                    Subtitle = "Secure access to your health records",
                    ThemeMode = "split",
                    Primary = "#0d9488",
                    Secondary = "#0f766e",
                    Background = "#f0fdfa",
                    Surface = "#ffffff",
                    Text = "#134e4a",
                    Muted = "#6b7280",
                    Border = "#99f6e4",
                    Error = "#dc2626",
                    Success = "#16a34a",
                    DarkPrimary = "#2dd4bf",
                    DarkSecondary = "#14b8a6",
                    DarkBackground = "#0a1a18",
                    DarkSurface = "#132e2b",
                    DarkText = "#f0fdfa",
                    DarkMuted = "#5eead4",
                    DarkBorder = "#115e59",
                    FontFamily = "Figtree",
                    FontFamilyAr = "Almarai",
                    HeadingSize = 28,
                    BodySize = 15,
                    HeadingWeight = 600,
                    BodyWeight = 400,
                    BorderRadius = 10,
                    BtnRadius = 8,
                    FormWidth = 420,
                    CardPadding = 36,
                    ElementGap = 16,
                    InputHeight = 46,
                    BtnSize = "md",
                    ForgotPassword = new(
                        "centered",
                        "Recover Access",
                        "Enter your registered email for verification"
                    ),
                    ResetPassword = new(
                        "centered",
                        "Set New Password",
                        "Choose a strong password for your account"
                    ),
                }
            ),
        ]);
    }
}
