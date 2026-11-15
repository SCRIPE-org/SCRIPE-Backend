using Identity.Domain.Entities;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Classic Free-tier login marketplace theme definitions.
/// </summary>
public static partial class LoginThemeSeeder
{
    private static void AddFreeClassicThemes(List<LoginTheme> themes, ref int order, DateTime now)
    {
        themes.AddRange(
            [
            // #4 — Warm Earth
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Warm Earth",
                    Slug = "warm-earth",
                    Desc = "Organic amber-and-cream tones inspired by natural materials.",
                    LongDesc =
                        "Warm Earth brings organic warmth with rich amber highlights, cream backgrounds, and elegant serif typography. Ideal for hospitality, real estate, and lifestyle brands.",
                    Category = "nature",
                    Accent = "#b45309",
                    Tags = "[\"warm\",\"organic\",\"amber\",\"serif\"]",
                    IsFree = true,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "split-right",
                    Headline = "Welcome Home",
                    Subtitle = "Sign in to your workspace",
                    ThemeMode = "split",
                    Primary = "#b45309",
                    Secondary = "#92400e",
                    Background = "#fffbeb",
                    Surface = "#fef3c7",
                    Text = "#292524",
                    Muted = "#78716c",
                    Border = "#d6d3d1",
                    Error = "#dc2626",
                    Success = "#15803d",
                    DarkPrimary = "#f59e0b",
                    DarkSecondary = "#d97706",
                    DarkBackground = "#1c1917",
                    DarkSurface = "#292524",
                    DarkText = "#fafaf9",
                    DarkMuted = "#a8a29e",
                    DarkBorder = "#44403c",
                    FontFamily = "Merriweather",
                    FontFamilyAr = "Amiri",
                    HeadingFont = "Merriweather",
                    HeadingSize = 28,
                    BodySize = 14,
                    HeadingWeight = 700,
                    BodyWeight = 400,
                    BorderRadius = 6,
                    BtnRadius = 4,
                    FormWidth = 400,
                    CardPadding = 32,
                    ElementGap = 16,
                    InputHeight = 44,
                    BtnSize = "md",
                    ForgotPassword = new(
                        "centered",
                        "Recover Access",
                        "Enter your email to receive a password reset"
                    ),
                    ResetPassword = new("centered", "New Password", "Create a new secure password"),
                }
            ),
            // #5 — Fresh Mint
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Fresh Mint",
                    Slug = "fresh-mint",
                    Desc = "Crisp emerald greens with an airy, health-conscious aesthetic.",
                    LongDesc =
                        "Fresh Mint delivers an energizing login experience with vibrant emerald greens and clean whitespace. Perfect for health, wellness, and eco-focused platforms.",
                    Category = "nature",
                    Accent = "#059669",
                    Tags = "[\"green\",\"fresh\",\"health\",\"eco\"]",
                    IsFree = true,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "centered",
                    Headline = "Good to See You",
                    Subtitle = "Sign in to continue your journey",
                    ThemeMode = "unified",
                    Primary = "#059669",
                    Secondary = "#047857",
                    Background = "#f0fdf4",
                    Surface = "#ffffff",
                    Text = "#14532d",
                    Muted = "#6b7280",
                    Border = "#d1d5db",
                    Error = "#dc2626",
                    Success = "#16a34a",
                    DarkPrimary = "#34d399",
                    DarkSecondary = "#10b981",
                    DarkBackground = "#0c1a14",
                    DarkSurface = "#14332a",
                    DarkText = "#ecfdf5",
                    DarkMuted = "#86efac",
                    DarkBorder = "#1a4d3a",
                    FontFamily = "Nunito",
                    FontFamilyAr = "Almarai",
                    HeadingSize = 26,
                    BodySize = 14,
                    HeadingWeight = 700,
                    BorderRadius = 16,
                    BtnRadius = 12,
                    FormWidth = 380,
                    CardPadding = 28,
                    ElementGap = 14,
                    InputHeight = 44,
                    BtnSize = "md",
                    ForgotPassword = new(
                        "centered",
                        "Reset Password",
                        "We'll send a link to your email"
                    ),
                    ResetPassword = new(
                        "centered",
                        "Choose New Password",
                        "Pick something strong and memorable"
                    ),
                }
            ),
            // #6 — Arctic White
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Arctic White",
                    Slug = "arctic-white",
                    Desc = "Ultra-clean whites with icy blue accents — distraction-free.",
                    LongDesc =
                        "Arctic White is an exercise in clarity. Snow-white backgrounds, delicate cool gray borders, and glacial blue accents create a serene, focused login experience.",
                    Category = "minimal",
                    Accent = "#6b7280",
                    Tags = "[\"white\",\"clean\",\"icy\",\"minimal\"]",
                    IsFree = true,
                    HasDark = true,
                    HasA11y = true,
                },
                new ThemeDesign
                {
                    Layout = "split-right",
                    Headline = "Sign In",
                    Subtitle = "Access your dashboard",
                    ThemeMode = "split",
                    Primary = "#6366f1",
                    Secondary = "#4f46e5",
                    Background = "#ffffff",
                    Surface = "#f9fafb",
                    Text = "#111827",
                    Muted = "#9ca3af",
                    Border = "#e5e7eb",
                    Error = "#ef4444",
                    Success = "#22c55e",
                    DarkPrimary = "#818cf8",
                    DarkSecondary = "#6366f1",
                    DarkBackground = "#111827",
                    DarkSurface = "#1f2937",
                    DarkText = "#f3f4f6",
                    DarkMuted = "#9ca3af",
                    DarkBorder = "#374151",
                    FontFamily = "Work Sans",
                    FontFamilyAr = "Tajawal",
                    HeadingSize = 28,
                    BodySize = 14,
                    HeadingWeight = 600,
                    BorderRadius = 10,
                    BtnRadius = 8,
                    FormWidth = 400,
                    CardPadding = 32,
                    ElementGap = 16,
                    InputHeight = 44,
                    BtnSize = "md",
                    ForgotPassword = new(
                        "centered",
                        "Password Reset",
                        "Enter your registered email address"
                    ),
                    ResetPassword = new(
                        "centered",
                        "New Password",
                        "Your new password must be at least 8 characters"
                    ),
                }
            ),
            ]
        );
    }
}
