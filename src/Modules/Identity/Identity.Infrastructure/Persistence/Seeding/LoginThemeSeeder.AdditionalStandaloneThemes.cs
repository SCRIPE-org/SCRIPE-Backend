using Identity.Domain.Entities;
using Identity.Domain.Enums;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Additional standalone add-on login marketplace theme definitions.
/// </summary>
public static partial class LoginThemeSeeder
{
    private static void AddAdditionalStandaloneThemes(
        List<LoginTheme> themes,
        ref int order,
        DateTime now
    )
    {
        themes.AddRange([
            // ═══════════════════════════════════════════════════════════
            // ADDITIONAL STANDALONE PURCHASE (3 more = 5 total)
            // ═══════════════════════════════════════════════════════════

            // #38 — Cloud Nine
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Cloud Nine",
                    Slug = "cloud-nine",
                    Desc = "Airy sky-blue gradients with floating, weightless aesthetics.",
                    LongDesc =
                        "Cloud Nine elevates your login with dreamy sky-blue gradients and cloud-like softness. The Lexend typeface was scientifically designed for maximum readability.",
                    Category = "creative",
                    Accent = "#0ea5e9",
                    Tags = "[\"cloud\",\"sky\",\"airy\",\"blue\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.StandaloneOnly,
                    Price = 29m,
                    HasDark = true,
                    IsNew = true,
                },
                new ThemeDesign
                {
                    Layout = "centered",
                    Headline = "You're on Cloud Nine",
                    Subtitle = "Sign in and soar",
                    ThemeMode = "unified",
                    Primary = "#0ea5e9",
                    Secondary = "#0284c7",
                    Background = "#f0f9ff",
                    Surface = "#ffffff",
                    Text = "#0c4a6e",
                    Muted = "#7dd3fc",
                    Border = "#bae6fd",
                    Error = "#ef4444",
                    Success = "#22c55e",
                    DarkPrimary = "#38bdf8",
                    DarkSecondary = "#0ea5e9",
                    DarkBackground = "#0c1929",
                    DarkSurface = "#0c4a6e",
                    DarkText = "#f0f9ff",
                    DarkMuted = "#7dd3fc",
                    DarkBorder = "#075985",
                    FontFamily = "Lexend",
                    FontFamilyAr = "Tajawal",
                    HeadingSize = 30,
                    BodySize = 14,
                    HeadingWeight = 600,
                    BorderRadius = 20,
                    BtnRadius = 16,
                    FormWidth = 380,
                    CardPadding = 32,
                    ElementGap = 16,
                    InputHeight = 46,
                    BtnSize = "md",
                    BgType = "gradient",
                    BgGradientFrom = "#f0f9ff",
                    BgGradientTo = "#e0f2fe",
                    BgGradientDirection = "180deg",
                    ForgotPassword = new(
                        "centered",
                        "Drifted Away?",
                        "Enter your email to float back"
                    ),
                    ResetPassword = new(
                        "centered",
                        "New Altitude",
                        "Set a new password and keep soaring"
                    ),
                }
            ),
            // #39 — Royal Purple
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Royal Purple",
                    Slug = "royal-purple",
                    Desc = "Regal deep purple with gold trim — majestic and commanding.",
                    LongDesc =
                        "Royal Purple commands attention with its deep regal tones and subtle gold accents. The Cinzel heading typeface evokes classical Roman authority for premium platforms.",
                    Category = "luxury",
                    Accent = "#6b21a8",
                    Tags = "[\"royal\",\"purple\",\"gold\",\"premium\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.StandaloneOnly,
                    Price = 49m,
                    IsFeatured = true,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "split-right",
                    Headline = "Royal Gateway",
                    Subtitle = "Your kingdom awaits",
                    ThemeMode = "split",
                    Primary = "#7e22ce",
                    Secondary = "#6b21a8",
                    Background = "#faf5ff",
                    Surface = "#ffffff",
                    Text = "#1e1b4b",
                    Muted = "#a78bfa",
                    Border = "#e9d5ff",
                    Error = "#dc2626",
                    Success = "#16a34a",
                    DarkPrimary = "#c084fc",
                    DarkSecondary = "#a855f7",
                    DarkBackground = "#13062e",
                    DarkSurface = "#2e1065",
                    DarkText = "#faf5ff",
                    DarkMuted = "#c4b5fd",
                    DarkBorder = "#4c1d95",
                    FontFamily = "Lato",
                    FontFamilyAr = "Scheherazade New",
                    HeadingFont = "Cinzel",
                    HeadingSize = 32,
                    BodySize = 14,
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
                        "Royal Summons",
                        "Enter your email to reclaim your throne"
                    ),
                    ResetPassword = new(
                        "centered",
                        "Crown Anew",
                        "Decree a new password for your realm"
                    ),
                }
            ),
            // #40 — Phosphor Green
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Phosphor Green",
                    Slug = "phosphor-green",
                    Desc = "Retro CRT monitor aesthetics with phosphor-green glow.",
                    LongDesc =
                        "Phosphor Green recreates the nostalgic glow of vintage CRT monitors. VT323 pixel font, scanline effects via custom CSS, and pure green-on-black create an unforgettable retro experience.",
                    Category = "dark",
                    Accent = "#4ade80",
                    Tags = "[\"retro\",\"crt\",\"phosphor\",\"pixel\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.StandaloneOnly,
                    Price = 39m,
                    IsNew = true,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "centered",
                    Headline = "> LOGIN_",
                    Subtitle = "ENTER CREDENTIALS TO PROCEED",
                    ThemeMode = "unified",
                    Primary = "#4ade80",
                    Secondary = "#22c55e",
                    Background = "#000000",
                    Surface = "#0a150a",
                    Text = "#4ade80",
                    Muted = "#166534",
                    Border = "#14532d",
                    Error = "#fbbf24",
                    Success = "#4ade80",
                    DarkPrimary = "#86efac",
                    DarkSecondary = "#4ade80",
                    DarkBackground = "#000000",
                    DarkSurface = "#050a05",
                    DarkText = "#86efac",
                    DarkMuted = "#166534",
                    DarkBorder = "#14532d",
                    FontFamily = "VT323",
                    FontFamilyAr = "Cairo",
                    HeadingSize = 28,
                    BodySize = 16,
                    HeadingWeight = 400,
                    BorderRadius = 0,
                    BtnRadius = 0,
                    FormWidth = 440,
                    CardPadding = 32,
                    ElementGap = 16,
                    InputHeight = 44,
                    BtnSize = "lg",
                    CustomCss =
                        "input { font-family: VT323, monospace !important; text-transform: uppercase; } button { font-family: VT323, monospace !important; text-transform: uppercase; letter-spacing: 2px; }",
                    ForgotPassword = new(
                        "centered",
                        "> RECOVERY_MODE",
                        "ENTER EMAIL TO INITIATE PASSWORD RESET"
                    ),
                    ResetPassword = new(
                        "centered",
                        "> NEW_PASSWORD_",
                        "ENTER NEW PASSWORD [MIN 8 CHARS]"
                    ),
                }
            ),
        ]);
    }
}
