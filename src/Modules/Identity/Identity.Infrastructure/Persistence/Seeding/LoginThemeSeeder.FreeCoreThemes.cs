using Identity.Domain.Entities;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Core Free-tier login marketplace theme definitions.
/// </summary>
public static partial class LoginThemeSeeder
{
    private static void AddFreeCoreThemes(List<LoginTheme> themes, ref int order, DateTime now)
    {
        themes.AddRange(
            [
            // ═══════════════════════════════════════════════════════════
            // FREE TIER (6 themes)
            // ═══════════════════════════════════════════════════════════

            // #1 — SCRIPE Default
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "SCRIPE Default",
                    Slug = "scripe-default",
                    Desc =
                        "The official SCRIPE login theme — clean, professional, and universally accessible.",
                    LongDesc =
                        "The default SCRIPE theme provides a polished, professional login experience with excellent readability and WCAG AA compliance. Features balanced spacing, modern Inter typography, and a refined blue accent palette.",
                    Category = "minimal",
                    Accent = "#3b82f6",
                    Tags = "[\"default\",\"professional\",\"accessible\",\"minimal\"]",
                    IsFree = true,
                    IsFeatured = true,
                    HasDark = true,
                    HasA11y = true,
                },
                new ThemeDesign
                {
                    Layout = "split-right",
                    Headline = "Welcome Back",
                    Subtitle = "Sign in to continue",
                    ThemeMode = "split",
                    Primary = "#3b82f6",
                    Secondary = "#2563eb",
                    Background = "#ffffff",
                    Surface = "#f8fafc",
                    Text = "#0f172a",
                    Muted = "#64748b",
                    Border = "#e2e8f0",
                    Error = "#ef4444",
                    Success = "#22c55e",
                    DarkPrimary = "#60a5fa",
                    DarkSecondary = "#3b82f6",
                    DarkBackground = "#0f172a",
                    DarkSurface = "#1e293b",
                    DarkText = "#f8fafc",
                    DarkMuted = "#94a3b8",
                    DarkBorder = "#334155",
                    FontFamily = "Inter",
                    FontFamilyAr = "Cairo",
                    HeadingSize = 28,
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
                        "Reset Your Access",
                        "Enter your email and we'll send a recovery link"
                    ),
                    ResetPassword = new(
                        "centered",
                        "Create New Password",
                        "Choose a strong password to secure your account"
                    ),
                }
            ),
            // #2 — Clean Slate
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Clean Slate",
                    Slug = "clean-slate",
                    Desc =
                        "Ultra-minimal design with refined slate tones — content speaks for itself.",
                    LongDesc =
                        "Clean Slate strips away visual noise to let your brand breathe. Subtle slate grays, generous whitespace, and DM Sans typography create a calm, trustworthy first impression.",
                    Category = "minimal",
                    Accent = "#475569",
                    Tags = "[\"minimal\",\"clean\",\"monochrome\",\"professional\"]",
                    IsFree = true,
                    HasDark = true,
                    HasA11y = true,
                },
                new ThemeDesign
                {
                    Layout = "centered",
                    Headline = "Welcome",
                    Subtitle = "Sign in to your account",
                    ThemeMode = "unified",
                    Primary = "#475569",
                    Secondary = "#334155",
                    Background = "#fafafa",
                    Surface = "#ffffff",
                    Text = "#1e293b",
                    Muted = "#94a3b8",
                    Border = "#e2e8f0",
                    Error = "#dc2626",
                    Success = "#16a34a",
                    DarkPrimary = "#94a3b8",
                    DarkSecondary = "#64748b",
                    DarkBackground = "#111827",
                    DarkSurface = "#1f2937",
                    DarkText = "#f9fafb",
                    DarkMuted = "#9ca3af",
                    DarkBorder = "#374151",
                    FontFamily = "DM Sans",
                    FontFamilyAr = "IBM Plex Sans Arabic",
                    HeadingSize = 26,
                    BodySize = 14,
                    HeadingWeight = 500,
                    BorderRadius = 8,
                    BtnRadius = 6,
                    FormWidth = 380,
                    CardPadding = 28,
                    ElementGap = 14,
                    InputHeight = 42,
                    BtnSize = "md",
                    ForgotPassword = new(
                        "centered",
                        "Forgot Password?",
                        "No worries — we'll email you a reset link"
                    ),
                    ResetPassword = new(
                        "centered",
                        "Set New Password",
                        "Enter your new password below"
                    ),
                }
            ),
            // #3 — Midnight Blue
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Midnight Blue",
                    Slug = "midnight-blue",
                    Desc = "Deep navy tones with a premium dark-first design.",
                    LongDesc =
                        "Midnight Blue is a dark-first theme with deep navy backgrounds, crisp white text, and electric blue accents. Perfect for tech companies and SaaS platforms that want a modern, powerful aesthetic.",
                    Category = "dark",
                    Accent = "#1e3a8a",
                    Tags = "[\"dark\",\"navy\",\"tech\",\"modern\"]",
                    IsFree = true,
                    HasDark = true,
                    HasA11y = true,
                },
                new ThemeDesign
                {
                    Layout = "split-left",
                    Headline = "Secure Portal",
                    Subtitle = "Enterprise access management",
                    ThemeMode = "split",
                    Primary = "#3b82f6",
                    Secondary = "#1e40af",
                    Background = "#0f172a",
                    Surface = "#1e293b",
                    Text = "#f1f5f9",
                    Muted = "#94a3b8",
                    Border = "#334155",
                    Error = "#f87171",
                    Success = "#4ade80",
                    DarkPrimary = "#60a5fa",
                    DarkSecondary = "#3b82f6",
                    DarkBackground = "#020617",
                    DarkSurface = "#0f172a",
                    DarkText = "#f8fafc",
                    DarkMuted = "#94a3b8",
                    DarkBorder = "#1e293b",
                    FontFamily = "Outfit",
                    FontFamilyAr = "Noto Kufi Arabic",
                    HeadingSize = 30,
                    BodySize = 14,
                    HeadingWeight = 700,
                    BorderRadius = 10,
                    BtnRadius = 8,
                    FormWidth = 420,
                    CardPadding = 36,
                    ElementGap = 16,
                    InputHeight = 46,
                    BtnSize = "md",
                    BgType = "gradient",
                    BgGradientFrom = "#0f172a",
                    BgGradientTo = "#1e3a8a",
                    BgGradientDirection = "135deg",
                    ForgotPassword = new(
                        "centered",
                        "Account Recovery",
                        "We'll help you regain access securely"
                    ),
                    ResetPassword = new(
                        "centered",
                        "Reset Credentials",
                        "Set a new password for your account"
                    ),
                }
            ),
            ]
        );
    }
}
