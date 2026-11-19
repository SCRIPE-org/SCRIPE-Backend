using Identity.Domain.Entities;
using Identity.Domain.Enums;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Additional Starter-tier login marketplace theme definitions (part 1).
/// </summary>
public static partial class LoginThemeSeeder
{
    private static void AddAdditionalStarterPart1(
        List<LoginTheme> themes,
        ref int order,
        DateTime now
    )
    {
        themes.AddRange([
            // ═══════════════════════════════════════════════════════════
            // ADDITIONAL STARTER TIER (6 more = 12 total)
            // ═══════════════════════════════════════════════════════════

            // #23 — Terracotta
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Terracotta",
                    Slug = "terracotta",
                    Desc = "Mediterranean clay-red tones with warm, earthy character.",
                    LongDesc =
                        "Terracotta brings the warmth of Mediterranean architecture with rich clay-red accents, warm stone backgrounds, and the elegant Crimson Pro typeface.",
                    Category = "nature",
                    Accent = "#c2410c",
                    Tags = "[\"terracotta\",\"mediterranean\",\"warm\",\"earthy\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 1,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "split-right",
                    Headline = "Benvenuto",
                    Subtitle = "Sign in to your workspace",
                    ThemeMode = "split",
                    Primary = "#c2410c",
                    Secondary = "#9a3412",
                    Background = "#fef2e8",
                    Surface = "#ffffff",
                    Text = "#292524",
                    Muted = "#78716c",
                    Border = "#d6d3d1",
                    Error = "#dc2626",
                    Success = "#15803d",
                    DarkPrimary = "#fb923c",
                    DarkSecondary = "#f97316",
                    DarkBackground = "#1c1410",
                    DarkSurface = "#2d2420",
                    DarkText = "#fef2e8",
                    DarkMuted = "#a8a29e",
                    DarkBorder = "#44403c",
                    FontFamily = "Crimson Pro",
                    FontFamilyAr = "Amiri",
                    HeadingSize = 30,
                    BodySize = 15,
                    HeadingWeight = 600,
                    BorderRadius = 6,
                    BtnRadius = 4,
                    FormWidth = 400,
                    CardPadding = 32,
                    ElementGap = 16,
                    InputHeight = 44,
                    BtnSize = "md",
                    ForgotPassword = new(
                        "centered",
                        "Lost Your Way?",
                        "Enter your email to recover access"
                    ),
                    ResetPassword = new(
                        "centered",
                        "Start Fresh",
                        "Set a new password for your account"
                    ),
                }
            ),
            // #24 — Lavender Dreams
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Lavender Dreams",
                    Slug = "lavender-dreams",
                    Desc = "Soft purple pastels with a dreamlike, calming aesthetic.",
                    LongDesc =
                        "Lavender Dreams creates a serene, inviting atmosphere with soft purple tones and gentle rounded corners. The Comfortaa typeface adds playful friendliness.",
                    Category = "elegant",
                    Accent = "#7c3aed",
                    Tags = "[\"lavender\",\"purple\",\"soft\",\"dreamy\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 1,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "centered",
                    Headline = "Sweet Dreams",
                    Subtitle = "Sign in to your sanctuary",
                    ThemeMode = "unified",
                    Primary = "#7c3aed",
                    Secondary = "#6d28d9",
                    Background = "#f5f3ff",
                    Surface = "#ffffff",
                    Text = "#1e1b4b",
                    Muted = "#a78bfa",
                    Border = "#ddd6fe",
                    Error = "#ef4444",
                    Success = "#22c55e",
                    DarkPrimary = "#a78bfa",
                    DarkSecondary = "#8b5cf6",
                    DarkBackground = "#0f0b1e",
                    DarkSurface = "#1e1842",
                    DarkText = "#f5f3ff",
                    DarkMuted = "#c4b5fd",
                    DarkBorder = "#3b0764",
                    FontFamily = "Comfortaa",
                    FontFamilyAr = "Tajawal",
                    HeadingSize = 28,
                    BodySize = 14,
                    HeadingWeight = 600,
                    BorderRadius = 22,
                    BtnRadius = 18,
                    FormWidth = 380,
                    CardPadding = 28,
                    ElementGap = 14,
                    InputHeight = 44,
                    BtnSize = "md",
                    ForgotPassword = new(
                        "centered",
                        "Need Help?",
                        "We'll send a magic link to your inbox"
                    ),
                    ResetPassword = new(
                        "centered",
                        "Dream Up a New One",
                        "Choose a memorable new password"
                    ),
                }
            ),
            // #25 — Carbon Fiber
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Carbon Fiber",
                    Slug = "carbon-fiber",
                    Desc = "Industrial dark theme with metallic silver accents.",
                    LongDesc =
                        "Carbon Fiber channels precision engineering with its dark charcoal background, metallic silver highlights, and Barlow Condensed typography. Built for performance-focused teams.",
                    Category = "dark",
                    Accent = "#a1a1aa",
                    Tags = "[\"carbon\",\"industrial\",\"metallic\",\"engineering\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 1,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "split-left",
                    Headline = "System Access",
                    Subtitle = "Authenticate to proceed",
                    ThemeMode = "split",
                    Primary = "#a1a1aa",
                    Secondary = "#71717a",
                    Background = "#18181b",
                    Surface = "#27272a",
                    Text = "#e4e4e7",
                    Muted = "#71717a",
                    Border = "#3f3f46",
                    Error = "#f87171",
                    Success = "#4ade80",
                    DarkPrimary = "#d4d4d8",
                    DarkSecondary = "#a1a1aa",
                    DarkBackground = "#09090b",
                    DarkSurface = "#18181b",
                    DarkText = "#fafafa",
                    DarkMuted = "#71717a",
                    DarkBorder = "#27272a",
                    FontFamily = "Barlow Condensed",
                    FontFamilyAr = "Cairo",
                    HeadingSize = 32,
                    BodySize = 14,
                    HeadingWeight = 700,
                    BorderRadius = 4,
                    BtnRadius = 2,
                    FormWidth = 420,
                    CardPadding = 32,
                    ElementGap = 16,
                    InputHeight = 46,
                    BtnSize = "lg",
                    ForgotPassword = new(
                        "centered",
                        "Retrieve Credentials",
                        "Enter your registered email address"
                    ),
                    ResetPassword = new(
                        "centered",
                        "Reset Credentials",
                        "Establish new authentication key"
                    ),
                }
            ),
        ]);
    }
}
