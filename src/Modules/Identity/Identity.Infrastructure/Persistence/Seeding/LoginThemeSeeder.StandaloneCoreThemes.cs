using Identity.Domain.Entities;
using Identity.Domain.Enums;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Core standalone purchasable login marketplace theme definitions.
/// </summary>
public static partial class LoginThemeSeeder
{
    private static void AddStandaloneCoreThemes(
        List<LoginTheme> themes,
        ref int order,
        DateTime now
    )
    {
        themes.AddRange([
            // ═══════════════════════════════════════════════════════════
            // STANDALONE PURCHASE (2 premium themes)
            // ═══════════════════════════════════════════════════════════

            // #19 — Diamond Black
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Diamond Black",
                    Slug = "diamond-black",
                    Desc = "Ultra-luxury dark theme with gold micro-accents — pure opulence.",
                    LongDesc =
                        "Diamond Black is the pinnacle of luxury login design. Jet-black backgrounds, brushed gold accents, and Bodoni Moda serif typography create an experience reserved for the most exclusive platforms.",
                    Category = "luxury",
                    Accent = "#fbbf24",
                    Tags = "[\"luxury\",\"black\",\"gold\",\"premium\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.StandaloneOnly,
                    Price = 79m,
                    IsFeatured = true,
                    IsNew = true,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "centered",
                    Headline = "Enter the Experience",
                    Subtitle = "Exclusive access awaits",
                    ThemeMode = "unified",
                    Primary = "#fbbf24",
                    Secondary = "#f59e0b",
                    Background = "#09090b",
                    Surface = "#18181b",
                    Text = "#fafafa",
                    Muted = "#a1a1aa",
                    Border = "#27272a",
                    Error = "#f87171",
                    Success = "#4ade80",
                    DarkPrimary = "#fde68a",
                    DarkSecondary = "#fbbf24",
                    DarkBackground = "#000000",
                    DarkSurface = "#09090b",
                    DarkText = "#fafafa",
                    DarkMuted = "#a1a1aa",
                    DarkBorder = "#18181b",
                    FontFamily = "Inter",
                    FontFamilyAr = "Aref Ruqaa",
                    HeadingFont = "Bodoni Moda",
                    HeadingSize = 36,
                    BodySize = 14,
                    HeadingWeight = 700,
                    BodyWeight = 400,
                    BorderRadius = 2,
                    BtnRadius = 0,
                    FormWidth = 420,
                    CardPadding = 40,
                    ElementGap = 20,
                    InputHeight = 50,
                    BtnSize = "lg",
                    ForgotPassword = new(
                        "centered",
                        "Recover Your Key",
                        "Enter your email to regain access"
                    ),
                    ResetPassword = new(
                        "centered",
                        "Set Your New Key",
                        "Choose an exceptional password"
                    ),
                }
            ),
            // #20 — Holographic
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Holographic",
                    Slug = "holographic",
                    Desc = "Iridescent multi-color gradient with futuristic aesthetics.",
                    LongDesc =
                        "Holographic creates a mesmerizing, iridescent login experience with shifting gradients from pink through blue to green. Bold Clash Display headings make a statement that your platform is cutting-edge.",
                    Category = "creative",
                    Accent = "#d946ef",
                    Tags = "[\"holographic\",\"iridescent\",\"futuristic\",\"bold\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.StandaloneOnly,
                    Price = 59m,
                    IsFeatured = true,
                    IsNew = true,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "split-right",
                    Headline = "The Future is Now",
                    Subtitle = "Authenticate to proceed",
                    ThemeMode = "split",
                    Primary = "#d946ef",
                    Secondary = "#06b6d4",
                    Background = "#fdf4ff",
                    Surface = "#ffffff",
                    Text = "#1e1b4b",
                    Muted = "#a78bfa",
                    Border = "#e9d5ff",
                    Error = "#ef4444",
                    Success = "#22c55e",
                    DarkPrimary = "#e879f9",
                    DarkSecondary = "#22d3ee",
                    DarkBackground = "#0f051a",
                    DarkSurface = "#1a0d2e",
                    DarkText = "#fdf4ff",
                    DarkMuted = "#c4b5fd",
                    DarkBorder = "#581c87",
                    FontFamily = "Inter",
                    FontFamilyAr = "El Messiri",
                    HeadingFont = "Outfit",
                    HeadingSize = 34,
                    BodySize = 14,
                    HeadingWeight = 800,
                    BodyWeight = 400,
                    BorderRadius = 16,
                    BtnRadius = 12,
                    FormWidth = 420,
                    CardPadding = 36,
                    ElementGap = 18,
                    InputHeight = 48,
                    BtnSize = "lg",
                    BgType = "gradient",
                    BgGradientFrom = "#fdf4ff",
                    BgGradientTo = "#ecfeff",
                    BgGradientDirection = "135deg",
                    DarkBgType = "gradient",
                    DarkBgGradientFrom = "#1a0d2e",
                    DarkBgGradientTo = "#0c1e2b",
                    ForgotPassword = new(
                        "centered",
                        "Lost Your Signal?",
                        "Enter your email for a holographic reset link"
                    ),
                    ResetPassword = new(
                        "centered",
                        "Recalibrate",
                        "Set your new access credentials"
                    ),
                }
            ),
        ]);
    }
}
