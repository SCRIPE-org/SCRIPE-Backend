using Identity.Domain.Entities;
using Identity.Domain.Enums;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Core Pro-tier login marketplace theme definitions (part 2).
/// </summary>
public static partial class LoginThemeSeeder
{
    private static void AddProThemesPart2(List<LoginTheme> themes, ref int order, DateTime now)
    {
        themes.AddRange(
            [
            // #15 — Aurora Borealis
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Aurora Borealis",
                    Slug = "aurora-borealis",
                    Desc = "Ethereal teal-to-purple gradient inspired by northern lights.",
                    LongDesc =
                        "Aurora Borealis sweeps your login page with the mystical colors of the northern lights. Shifting teal-to-purple gradients and generous spacing create a mesmerizing first impression.",
                    Category = "creative",
                    Accent = "#14b8a6",
                    Tags = "[\"aurora\",\"teal\",\"purple\",\"ethereal\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 2,
                    IsFeatured = true,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "split-left",
                    Headline = "Under the Lights",
                    Subtitle = "Sign in to illuminate your workspace",
                    ThemeMode = "split",
                    Primary = "#14b8a6",
                    Secondary = "#7c3aed",
                    Background = "#042f2e",
                    Surface = "#0f3d3c",
                    Text = "#ccfbf1",
                    Muted = "#5eead4",
                    Border = "#115e59",
                    Error = "#f87171",
                    Success = "#4ade80",
                    DarkPrimary = "#2dd4bf",
                    DarkSecondary = "#8b5cf6",
                    DarkBackground = "#021716",
                    DarkSurface = "#042f2e",
                    DarkText = "#ccfbf1",
                    DarkMuted = "#5eead4",
                    DarkBorder = "#0d4a49",
                    FontFamily = "Outfit",
                    FontFamilyAr = "Almarai",
                    HeadingSize = 32,
                    BodySize = 14,
                    HeadingWeight = 700,
                    BorderRadius = 14,
                    BtnRadius = 10,
                    FormWidth = 420,
                    CardPadding = 36,
                    ElementGap = 16,
                    InputHeight = 46,
                    BtnSize = "md",
                    BgType = "gradient",
                    BgGradientFrom = "#042f2e",
                    BgGradientTo = "#2e1065",
                    BgGradientDirection = "135deg",
                    ForgotPassword = new(
                        "centered",
                        "Lost Your Way?",
                        "Enter your email to find the path back"
                    ),
                    ResetPassword = new(
                        "centered",
                        "New Dawn",
                        "Set a new password and step into the light"
                    ),
                }
            ),
            // #16 — Tokyo Night
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Tokyo Night",
                    Slug = "tokyo-night",
                    Desc = "Neon magenta on dark — inspired by Tokyo's electric nightscape.",
                    LongDesc =
                        "Tokyo Night captures the electric energy of Shibuya at midnight. Deep charcoal backgrounds, vibrant magenta accents, and Space Mono typography create a striking developer-friendly aesthetic.",
                    Category = "dark",
                    Accent = "#c026d3",
                    Tags = "[\"tokyo\",\"neon\",\"magenta\",\"nightlife\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 2,
                    IsNew = true,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "split-left",
                    Headline = "東京 Night",
                    Subtitle = "Authenticate to access your system",
                    ThemeMode = "split",
                    Primary = "#c026d3",
                    Secondary = "#a21caf",
                    Background = "#0a0a0f",
                    Surface = "#161622",
                    Text = "#f5f3ff",
                    Muted = "#d8b4fe",
                    Border = "#3b0764",
                    Error = "#f87171",
                    Success = "#4ade80",
                    DarkPrimary = "#e879f9",
                    DarkSecondary = "#d946ef",
                    DarkBackground = "#050507",
                    DarkSurface = "#0a0a0f",
                    DarkText = "#f5f3ff",
                    DarkMuted = "#d8b4fe",
                    DarkBorder = "#581c87",
                    FontFamily = "Space Mono",
                    FontFamilyAr = "Cairo",
                    HeadingSize = 28,
                    BodySize = 13,
                    HeadingWeight = 700,
                    BorderRadius = 8,
                    BtnRadius = 6,
                    FormWidth = 400,
                    CardPadding = 32,
                    ElementGap = 14,
                    InputHeight = 44,
                    BtnSize = "md",
                    ForgotPassword = new(
                        "centered",
                        "パスワード Reset",
                        "Enter your email for a recovery code"
                    ),
                    ResetPassword = new(
                        "centered",
                        "New Passcode",
                        "Establish your new access key"
                    ),
                }
            ),
            ]
        );
    }
}
