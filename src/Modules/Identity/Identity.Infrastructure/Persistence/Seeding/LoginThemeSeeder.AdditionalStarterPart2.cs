using Identity.Domain.Entities;
using Identity.Domain.Enums;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Additional Starter-tier login marketplace theme definitions (part 2).
/// </summary>
public static partial class LoginThemeSeeder
{
    private static void AddAdditionalStarterPart2(
        List<LoginTheme> themes,
        ref int order,
        DateTime now
    )
    {
        themes.AddRange([
            // #26 — Electric Lime
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Electric Lime",
                    Slug = "electric-lime",
                    Desc = "Bold neon lime on clean white — energetic and fearless.",
                    LongDesc =
                        "Electric Lime makes a bold statement with vibrant lime-green accents against crisp whites. The Rubik typeface adds geometric precision to this high-energy design.",
                    Category = "creative",
                    Accent = "#65a30d",
                    Tags = "[\"lime\",\"neon\",\"bold\",\"energetic\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 1,
                    IsNew = true,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "split-right",
                    Headline = "Let's Go!",
                    Subtitle = "Sign in and get things done",
                    ThemeMode = "split",
                    Primary = "#65a30d",
                    Secondary = "#4d7c0f",
                    Background = "#f7fee7",
                    Surface = "#ffffff",
                    Text = "#1a2e05",
                    Muted = "#84cc16",
                    Border = "#bef264",
                    Error = "#dc2626",
                    Success = "#16a34a",
                    DarkPrimary = "#a3e635",
                    DarkSecondary = "#84cc16",
                    DarkBackground = "#0a1205",
                    DarkSurface = "#1a2e10",
                    DarkText = "#f7fee7",
                    DarkMuted = "#bef264",
                    DarkBorder = "#365314",
                    FontFamily = "Rubik",
                    FontFamilyAr = "El Messiri",
                    HeadingSize = 30,
                    BodySize = 14,
                    HeadingWeight = 700,
                    BorderRadius = 12,
                    BtnRadius = 8,
                    FormWidth = 400,
                    CardPadding = 32,
                    ElementGap = 16,
                    InputHeight = 44,
                    BtnSize = "md",
                    ForgotPassword = new(
                        "centered",
                        "Forgot? No Problem!",
                        "Enter your email for a quick reset"
                    ),
                    ResetPassword = new("centered", "Power Up", "Set a strong new password"),
                }
            ),
            // #27 — Burgundy Wine
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Burgundy Wine",
                    Slug = "burgundy-wine",
                    Desc = "Deep wine-red tones with classic, timeless sophistication.",
                    LongDesc =
                        "Burgundy Wine delivers old-world sophistication with rich crimson-burgundy tones and the refined EB Garamond serif typeface. Perfect for law firms, luxury brands, and heritage organizations.",
                    Category = "luxury",
                    Accent = "#881337",
                    Tags = "[\"burgundy\",\"wine\",\"classic\",\"sophisticated\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 1,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "split-right",
                    Headline = "Distinguished Access",
                    Subtitle = "Enter your credentials",
                    ThemeMode = "split",
                    Primary = "#881337",
                    Secondary = "#9f1239",
                    Background = "#fff1f2",
                    Surface = "#ffffff",
                    Text = "#1c1917",
                    Muted = "#78716c",
                    Border = "#d6d3d1",
                    Error = "#dc2626",
                    Success = "#15803d",
                    DarkPrimary = "#fb7185",
                    DarkSecondary = "#f43f5e",
                    DarkBackground = "#1a0a0e",
                    DarkSurface = "#2d151a",
                    DarkText = "#fff1f2",
                    DarkMuted = "#fda4af",
                    DarkBorder = "#4c0519",
                    FontFamily = "Source Serif Pro",
                    FontFamilyAr = "Scheherazade New",
                    HeadingFont = "EB Garamond",
                    HeadingSize = 32,
                    BodySize = 15,
                    HeadingWeight = 600,
                    BodyWeight = 400,
                    BorderRadius = 4,
                    BtnRadius = 2,
                    FormWidth = 420,
                    CardPadding = 36,
                    ElementGap = 16,
                    InputHeight = 46,
                    BtnSize = "md",
                    ForgotPassword = new(
                        "centered",
                        "Recover Access",
                        "Provide your email for credential recovery"
                    ),
                    ResetPassword = new(
                        "centered",
                        "Renew Credentials",
                        "Establish a new secure password"
                    ),
                }
            ),
            // #28 — Pacific Reef
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Pacific Reef",
                    Slug = "pacific-reef",
                    Desc = "Deep ocean teal with coral warmth — inspired by tropical reefs.",
                    LongDesc =
                        "Pacific Reef blends deep ocean teals with warm coral accents, creating a vibrant yet professional login. The Josefin Sans typeface adds geometric elegance.",
                    Category = "nature",
                    Accent = "#0f766e",
                    Tags = "[\"ocean\",\"teal\",\"coral\",\"tropical\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 1,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "split-left",
                    Headline = "Deep Dive",
                    Subtitle = "Sign in to explore your workspace",
                    ThemeMode = "split",
                    Primary = "#0f766e",
                    Secondary = "#115e59",
                    Background = "#f0fdfa",
                    Surface = "#ffffff",
                    Text = "#134e4a",
                    Muted = "#5eead4",
                    Border = "#99f6e4",
                    Error = "#f97316",
                    Success = "#16a34a",
                    DarkPrimary = "#2dd4bf",
                    DarkSecondary = "#14b8a6",
                    DarkBackground = "#042f2e",
                    DarkSurface = "#0f3d3c",
                    DarkText = "#f0fdfa",
                    DarkMuted = "#5eead4",
                    DarkBorder = "#115e59",
                    FontFamily = "Josefin Sans",
                    FontFamilyAr = "Almarai",
                    HeadingSize = 30,
                    BodySize = 14,
                    HeadingWeight = 600,
                    BorderRadius = 12,
                    BtnRadius = 8,
                    FormWidth = 400,
                    CardPadding = 32,
                    ElementGap = 16,
                    InputHeight = 44,
                    BtnSize = "md",
                    ForgotPassword = new(
                        "centered",
                        "Surface for Air",
                        "Enter your email to recover your access"
                    ),
                    ResetPassword = new(
                        "centered",
                        "Resurface",
                        "Create a new password and dive back in"
                    ),
                }
            ),
        ]);
    }
}
