using Identity.Domain.Entities;
using Identity.Domain.Enums;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Additional Enterprise-tier login marketplace theme definitions.
/// </summary>
public static partial class LoginThemeSeeder
{
    private static void AddAdditionalEnterpriseThemes(
        List<LoginTheme> themes,
        ref int order,
        DateTime now
    )
    {
        themes.AddRange([
            // ═══════════════════════════════════════════════════════════
            // ADDITIONAL ENTERPRISE TIER (3 more = 5 total)
            // ═══════════════════════════════════════════════════════════

            // #35 — Steel Vault
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Steel Vault",
                    Slug = "steel-vault",
                    Desc = "Cold steel security theme — maximum trust, zero distraction.",
                    LongDesc =
                        "Steel Vault is purpose-built for high-security environments. Cold steel grays, minimal ornamentation, and IBM Plex Sans typography communicate institutional authority and data protection.",
                    Category = "corporate",
                    Accent = "#374151",
                    Industry = "security",
                    Tags = "[\"steel\",\"security\",\"vault\",\"institutional\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 3,
                    HasDark = true,
                    HasA11y = true,
                },
                new ThemeDesign
                {
                    Layout = "centered",
                    Headline = "Secure Access Point",
                    Subtitle = "Multi-factor authentication required",
                    ThemeMode = "unified",
                    Primary = "#374151",
                    Secondary = "#1f2937",
                    Background = "#f9fafb",
                    Surface = "#ffffff",
                    Text = "#111827",
                    Muted = "#6b7280",
                    Border = "#d1d5db",
                    Error = "#dc2626",
                    Success = "#16a34a",
                    DarkPrimary = "#9ca3af",
                    DarkSecondary = "#6b7280",
                    DarkBackground = "#111827",
                    DarkSurface = "#1f2937",
                    DarkText = "#f9fafb",
                    DarkMuted = "#6b7280",
                    DarkBorder = "#374151",
                    FontFamily = "IBM Plex Sans",
                    FontFamilyAr = "IBM Plex Sans Arabic",
                    HeadingSize = 26,
                    BodySize = 14,
                    HeadingWeight = 600,
                    BorderRadius = 6,
                    BtnRadius = 4,
                    FormWidth = 400,
                    CardPadding = 32,
                    ElementGap = 16,
                    InputHeight = 46,
                    BtnSize = "lg",
                    ForgotPassword = new(
                        "centered",
                        "Credential Recovery",
                        "Submit your email for identity verification"
                    ),
                    ResetPassword = new(
                        "centered",
                        "Reset Passphrase",
                        "New passphrase must meet security policy"
                    ),
                }
            ),
            // #36 — Zen Garden
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Zen Garden",
                    Slug = "zen-garden",
                    Desc = "Japanese-inspired calm with warm neutrals and precise spacing.",
                    LongDesc =
                        "Zen Garden draws from Japanese design philosophy — ma (negative space), wabi-sabi imperfection, and natural harmony. The Noto Serif JP influence creates tranquil authority.",
                    Category = "elegant",
                    Accent = "#78716c",
                    Tags = "[\"zen\",\"japanese\",\"calm\",\"harmony\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 3,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "centered",
                    Headline = "静寂 Serenity",
                    Subtitle = "Enter your credentials mindfully",
                    ThemeMode = "unified",
                    Primary = "#78716c",
                    Secondary = "#57534e",
                    Background = "#fafaf9",
                    Surface = "#ffffff",
                    Text = "#1c1917",
                    Muted = "#a8a29e",
                    Border = "#e7e5e4",
                    Error = "#dc2626",
                    Success = "#15803d",
                    DarkPrimary = "#a8a29e",
                    DarkSecondary = "#78716c",
                    DarkBackground = "#1c1917",
                    DarkSurface = "#292524",
                    DarkText = "#fafaf9",
                    DarkMuted = "#78716c",
                    DarkBorder = "#44403c",
                    FontFamily = "Noto Sans",
                    FontFamilyAr = "Noto Kufi Arabic",
                    HeadingSize = 26,
                    BodySize = 14,
                    HeadingWeight = 400,
                    BorderRadius = 2,
                    BtnRadius = 0,
                    FormWidth = 380,
                    CardPadding = 40,
                    ElementGap = 20,
                    InputHeight = 44,
                    BtnSize = "md",
                    ForgotPassword = new(
                        "centered",
                        "Path Forgotten",
                        "Enter your email to rediscover access"
                    ),
                    ResetPassword = new(
                        "centered",
                        "Begin Again",
                        "Choose a new password with intention"
                    ),
                }
            ),
            // #37 — Ember Glow
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Ember Glow",
                    Slug = "ember-glow",
                    Desc = "Deep red-orange embers on dark — smoldering intensity.",
                    LongDesc =
                        "Ember Glow captures the beauty of dying embers with deep red-orange tones against charcoal darkness. The Bitter typeface adds newspaper-like authority.",
                    Category = "dark",
                    Accent = "#dc2626",
                    Industry = "media",
                    Tags = "[\"ember\",\"fire\",\"dark\",\"intense\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 3,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "split-left",
                    Headline = "Ignite",
                    Subtitle = "Sign in to fuel your work",
                    ThemeMode = "split",
                    Primary = "#dc2626",
                    Secondary = "#b91c1c",
                    Background = "#1c1917",
                    Surface = "#292524",
                    Text = "#fafaf9",
                    Muted = "#a8a29e",
                    Border = "#44403c",
                    Error = "#fbbf24",
                    Success = "#4ade80",
                    DarkPrimary = "#f87171",
                    DarkSecondary = "#ef4444",
                    DarkBackground = "#0c0a09",
                    DarkSurface = "#1c1917",
                    DarkText = "#fafaf9",
                    DarkMuted = "#a8a29e",
                    DarkBorder = "#292524",
                    FontFamily = "Bitter",
                    FontFamilyAr = "Amiri",
                    HeadingSize = 32,
                    BodySize = 14,
                    HeadingWeight = 700,
                    BorderRadius = 8,
                    BtnRadius = 6,
                    FormWidth = 420,
                    CardPadding = 36,
                    ElementGap = 16,
                    InputHeight = 46,
                    BtnSize = "lg",
                    BgType = "gradient",
                    BgGradientFrom = "#1c1917",
                    BgGradientTo = "#450a0a",
                    BgGradientDirection = "135deg",
                    ForgotPassword = new(
                        "centered",
                        "Reignite",
                        "Enter your email to spark a recovery"
                    ),
                    ResetPassword = new(
                        "centered",
                        "Forge New Flames",
                        "Set a new password from the ashes"
                    ),
                }
            ),
        ]);
    }
}
