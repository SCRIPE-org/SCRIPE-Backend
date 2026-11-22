using Identity.Domain.Entities;
using Identity.Domain.Enums;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Editorial Starter-tier login marketplace theme definitions.
/// </summary>
public static partial class LoginThemeSeeder
{
    private static void AddStarterEditorialThemes(
        List<LoginTheme> themes,
        ref int order,
        DateTime now
    )
    {
        themes.AddRange([
            // #10 — Rose Garden
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Rose Garden",
                    Slug = "rose-garden",
                    Desc = "Elegant rose-crimson tones with refined serif typography.",
                    LongDesc =
                        "Rose Garden brings timeless elegance with deep rose accents and Playfair Display headings. Perfect for fashion, beauty, and luxury lifestyle brands.",
                    Category = "elegant",
                    Accent = "#e11d48",
                    Tags = "[\"rose\",\"elegant\",\"serif\",\"luxury\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 1,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "split-right",
                    Headline = "Welcome, Beautiful",
                    Subtitle = "Sign in to your world",
                    ThemeMode = "split",
                    Primary = "#e11d48",
                    Secondary = "#be123c",
                    Background = "#fff1f2",
                    Surface = "#ffffff",
                    Text = "#1c1917",
                    Muted = "#a8a29e",
                    Border = "#fecdd3",
                    Error = "#dc2626",
                    Success = "#16a34a",
                    DarkPrimary = "#fb7185",
                    DarkSecondary = "#f43f5e",
                    DarkBackground = "#1a0a10",
                    DarkSurface = "#2d1520",
                    DarkText = "#fff1f2",
                    DarkMuted = "#fda4af",
                    DarkBorder = "#4c0519",
                    FontFamily = "Lato",
                    FontFamilyAr = "Scheherazade New",
                    HeadingFont = "Playfair Display",
                    HeadingSize = 32,
                    BodySize = 14,
                    HeadingWeight = 700,
                    BodyWeight = 400,
                    BorderRadius = 4,
                    BtnRadius = 2,
                    FormWidth = 400,
                    CardPadding = 36,
                    ElementGap = 16,
                    InputHeight = 46,
                    BtnSize = "md",
                    ForgotPassword = new(
                        "centered",
                        "Forgot Your Key?",
                        "We'll send a recovery link to your inbox"
                    ),
                    ResetPassword = new(
                        "centered",
                        "Bloom Anew",
                        "Choose a fresh, strong password"
                    ),
                }
            ),
            // #11 — Cherry Blossom
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Cherry Blossom",
                    Slug = "cherry-blossom",
                    Desc = "Soft pinks and warm whites — gentle, inviting aesthetics.",
                    LongDesc =
                        "Cherry Blossom captures the delicate beauty of spring with soft pink tones, rounded elements, and the friendly Quicksand typeface. Ideal for education and community platforms.",
                    Category = "elegant",
                    Accent = "#ec4899",
                    Tags = "[\"pink\",\"soft\",\"friendly\",\"rounded\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 1,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "centered",
                    Headline = "Hello Again!",
                    Subtitle = "We missed you — sign in below",
                    ThemeMode = "unified",
                    Primary = "#ec4899",
                    Secondary = "#db2777",
                    Background = "#fdf2f8",
                    Surface = "#ffffff",
                    Text = "#1f2937",
                    Muted = "#9ca3af",
                    Border = "#f9a8d4",
                    Error = "#ef4444",
                    Success = "#22c55e",
                    DarkPrimary = "#f472b6",
                    DarkSecondary = "#ec4899",
                    DarkBackground = "#1a0a14",
                    DarkSurface = "#2d1522",
                    DarkText = "#fdf2f8",
                    DarkMuted = "#f9a8d4",
                    DarkBorder = "#831843",
                    FontFamily = "Quicksand",
                    FontFamilyAr = "Tajawal",
                    HeadingSize = 28,
                    BodySize = 14,
                    HeadingWeight = 600,
                    BorderRadius = 20,
                    BtnRadius = 16,
                    FormWidth = 380,
                    CardPadding = 28,
                    ElementGap = 14,
                    InputHeight = 44,
                    BtnSize = "md",
                    ForgotPassword = new(
                        "centered",
                        "Oops, Forgot?",
                        "No worries — enter your email below"
                    ),
                    ResetPassword = new(
                        "centered",
                        "Pick a New One",
                        "Create a password you'll remember"
                    ),
                }
            ),
            // #12 — Monokai Dark
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Monokai Dark",
                    Slug = "monokai-dark",
                    Desc = "Developer-inspired dark theme with neon green accents.",
                    LongDesc =
                        "Monokai Dark is built for developers. JetBrains Mono typography, terminal-green accents, and a pitch-dark background create a login that feels like home for engineering teams.",
                    Category = "dark",
                    Accent = "#a3e635",
                    Tags = "[\"developer\",\"monokai\",\"terminal\",\"neon\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 1,
                    IsNew = true,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "split-left",
                    Headline = "dev.authenticate()",
                    Subtitle = "// sign in to continue",
                    ThemeMode = "split",
                    Primary = "#a3e635",
                    Secondary = "#84cc16",
                    Background = "#18181b",
                    Surface = "#27272a",
                    Text = "#fafafa",
                    Muted = "#71717a",
                    Border = "#3f3f46",
                    Error = "#f87171",
                    Success = "#4ade80",
                    DarkPrimary = "#bef264",
                    DarkSecondary = "#a3e635",
                    DarkBackground = "#09090b",
                    DarkSurface = "#18181b",
                    DarkText = "#fafafa",
                    DarkMuted = "#a1a1aa",
                    DarkBorder = "#27272a",
                    FontFamily = "JetBrains Mono",
                    FontFamilyAr = "Cairo",
                    HeadingSize = 24,
                    BodySize = 13,
                    HeadingWeight = 700,
                    BorderRadius = 6,
                    BtnRadius = 4,
                    FormWidth = 420,
                    CardPadding = 32,
                    ElementGap = 14,
                    InputHeight = 42,
                    BtnSize = "md",
                    ForgotPassword = new(
                        "centered",
                        "await resetToken()",
                        "// enter email for recovery link"
                    ),
                    ResetPassword = new(
                        "centered",
                        "setNewPassword()",
                        "// minimum 8 chars, mixed case"
                    ),
                }
            ),
        ]);
    }
}
