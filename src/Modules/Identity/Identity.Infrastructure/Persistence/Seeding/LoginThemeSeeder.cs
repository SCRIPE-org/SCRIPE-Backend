// FILE-EXCEPTION: file length
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Seeds built-in login themes for the theme marketplace.
/// Strategy: SEED ONCE (only if LoginThemes table is empty).
/// These are system themes (IsSystem = true) — cannot be deleted by admins.
/// </summary>
public static class LoginThemeSeeder
{
    public static async Task SeedIfEmptyAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct = default
    )
    {
        if (await context.LoginThemes.AnyAsync(ct))
        {
            logger.LogInformation("LoginThemes already seeded — skipping");
            return;
        }

        logger.LogInformation("Seeding built-in login themes...");

        var themes = GetBuiltInThemes();
        await context.LoginThemes.AddRangeAsync(themes, ct);
        await context.SaveChangesAsync(ct);

        logger.LogInformation("Seeded {Count} built-in login themes", themes.Count);
    }

    private static List<LoginTheme> GetBuiltInThemes()
    {
        var now = DateTime.UtcNow;
        int order = 0;

        return new List<LoginTheme>
        {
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
            // ═══════════════════════════════════════════════════════════
            // STARTER TIER — Edition-gated, Level 1 (6 themes)
            // ═══════════════════════════════════════════════════════════

            // #7 — Ocean Breeze
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Ocean Breeze",
                    Slug = "ocean-breeze",
                    Desc = "Cool cyan waves with a breezy, optimistic feel.",
                    LongDesc =
                        "Ocean Breeze captures the tranquility of coastal waters with refreshing cyan tones and soft gradients. Poppins typography adds a friendly, approachable voice.",
                    Category = "creative",
                    Accent = "#0891b2",
                    Tags = "[\"ocean\",\"cyan\",\"creative\",\"gradient\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 1,
                    IsNew = true,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "split-left",
                    Headline = "Dive Back In",
                    Subtitle = "Your workspace awaits",
                    ThemeMode = "split",
                    Primary = "#0891b2",
                    Secondary = "#0e7490",
                    Background = "#ecfeff",
                    Surface = "#ffffff",
                    Text = "#164e63",
                    Muted = "#67e8f9",
                    Border = "#a5f3fc",
                    Error = "#ef4444",
                    Success = "#22c55e",
                    DarkPrimary = "#22d3ee",
                    DarkSecondary = "#06b6d4",
                    DarkBackground = "#0c1e2b",
                    DarkSurface = "#164e63",
                    DarkText = "#ecfeff",
                    DarkMuted = "#67e8f9",
                    DarkBorder = "#155e75",
                    FontFamily = "Poppins",
                    FontFamilyAr = "Cairo",
                    HeadingSize = 30,
                    BodySize = 14,
                    HeadingWeight = 600,
                    BorderRadius = 14,
                    BtnRadius = 10,
                    FormWidth = 400,
                    CardPadding = 32,
                    ElementGap = 16,
                    InputHeight = 46,
                    BtnSize = "md",
                    BgType = "gradient",
                    BgGradientFrom = "#ecfeff",
                    BgGradientTo = "#cffafe",
                    BgGradientDirection = "180deg",
                    ForgotPassword = new(
                        "centered",
                        "Lost at Sea?",
                        "We'll send a rescue link to your inbox"
                    ),
                    ResetPassword = new(
                        "centered",
                        "Set Your Anchor",
                        "Choose a strong new password"
                    ),
                }
            ),
            // #8 — Sunset Glow
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Sunset Glow",
                    Slug = "sunset-glow",
                    Desc = "Warm orange-to-pink gradient with a vibrant, energetic feel.",
                    LongDesc =
                        "Sunset Glow ignites your login page with a warm orange-to-pink palette. The Raleway typeface adds elegance while bold gradients create visual excitement.",
                    Category = "creative",
                    Accent = "#ea580c",
                    Tags = "[\"sunset\",\"orange\",\"warm\",\"gradient\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 1,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "split-right",
                    Headline = "Welcome Back",
                    Subtitle = "Continue where you left off",
                    ThemeMode = "split",
                    Primary = "#ea580c",
                    Secondary = "#dc2626",
                    Background = "#fff7ed",
                    Surface = "#ffffff",
                    Text = "#431407",
                    Muted = "#a8a29e",
                    Border = "#fed7aa",
                    Error = "#dc2626",
                    Success = "#16a34a",
                    DarkPrimary = "#fb923c",
                    DarkSecondary = "#f97316",
                    DarkBackground = "#1c1210",
                    DarkSurface = "#2d1f1a",
                    DarkText = "#fff7ed",
                    DarkMuted = "#d6d3d1",
                    DarkBorder = "#44403c",
                    FontFamily = "Raleway",
                    FontFamilyAr = "El Messiri",
                    HeadingSize = 30,
                    BodySize = 14,
                    HeadingWeight = 700,
                    BorderRadius = 16,
                    BtnRadius = 12,
                    FormWidth = 400,
                    CardPadding = 32,
                    ElementGap = 16,
                    InputHeight = 46,
                    BtnSize = "md",
                    BgType = "gradient",
                    BgGradientFrom = "#fff7ed",
                    BgGradientTo = "#fef2f2",
                    BgGradientDirection = "135deg",
                    ForgotPassword = new(
                        "centered",
                        "Need a Reset?",
                        "Enter your email to get back on track"
                    ),
                    ResetPassword = new("centered", "Fresh Start", "Create your new password"),
                }
            ),
            // #9 — Indigo Nights
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Indigo Nights",
                    Slug = "indigo-nights",
                    Desc = "Deep indigo with electric violet accents — moody and modern.",
                    LongDesc =
                        "Indigo Nights wraps your login in deep purple darkness with electric violet highlights. Space Grotesk typography brings a futuristic edge to every element.",
                    Category = "dark",
                    Accent = "#4f46e5",
                    Tags = "[\"indigo\",\"dark\",\"violet\",\"futuristic\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 1,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "centered",
                    Headline = "Enter the Void",
                    Subtitle = "Authenticate to continue",
                    ThemeMode = "unified",
                    Primary = "#6366f1",
                    Secondary = "#4f46e5",
                    Background = "#1e1b4b",
                    Surface = "#312e81",
                    Text = "#e0e7ff",
                    Muted = "#a5b4fc",
                    Border = "#4338ca",
                    Error = "#f87171",
                    Success = "#4ade80",
                    DarkPrimary = "#818cf8",
                    DarkSecondary = "#6366f1",
                    DarkBackground = "#0f0d2e",
                    DarkSurface = "#1e1b4b",
                    DarkText = "#e0e7ff",
                    DarkMuted = "#a5b4fc",
                    DarkBorder = "#3730a3",
                    FontFamily = "Space Grotesk",
                    FontFamilyAr = "IBM Plex Sans Arabic",
                    HeadingSize = 32,
                    BodySize = 14,
                    HeadingWeight = 700,
                    BorderRadius = 12,
                    BtnRadius = 8,
                    FormWidth = 400,
                    CardPadding = 36,
                    ElementGap = 16,
                    InputHeight = 46,
                    BtnSize = "lg",
                    BgType = "gradient",
                    BgGradientFrom = "#1e1b4b",
                    BgGradientTo = "#312e81",
                    BgGradientDirection = "180deg",
                    ForgotPassword = new(
                        "centered",
                        "Lost in the Stars?",
                        "We'll beam a reset link your way"
                    ),
                    ResetPassword = new(
                        "centered",
                        "New Access Code",
                        "Set your new authentication credential"
                    ),
                }
            ),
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
            // ═══════════════════════════════════════════════════════════
            // PROFESSIONAL TIER — Edition-gated, Level 2 (4 themes)
            // ═══════════════════════════════════════════════════════════

            // #13 — Neon Pulse
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Neon Pulse",
                    Slug = "neon-pulse",
                    Desc = "Electric violet-to-cyan gradient with cyberpunk energy.",
                    LongDesc =
                        "Neon Pulse electrifies your login with a violet-to-cyan gradient and plasma-like glow effects. Sora typography provides clean readability against vivid backgrounds.",
                    Category = "creative",
                    Accent = "#8b5cf6",
                    Tags = "[\"neon\",\"cyberpunk\",\"gradient\",\"electric\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 2,
                    IsFeatured = true,
                    IsNew = true,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "centered",
                    Headline = "Jack In",
                    Subtitle = "Initialize your session",
                    ThemeMode = "unified",
                    Primary = "#8b5cf6",
                    Secondary = "#06b6d4",
                    Background = "#0f0a1a",
                    Surface = "#1a1033",
                    Text = "#f5f3ff",
                    Muted = "#c4b5fd",
                    Border = "#4c1d95",
                    Error = "#f87171",
                    Success = "#4ade80",
                    DarkPrimary = "#a78bfa",
                    DarkSecondary = "#22d3ee",
                    DarkBackground = "#050210",
                    DarkSurface = "#0f0a1a",
                    DarkText = "#f5f3ff",
                    DarkMuted = "#c4b5fd",
                    DarkBorder = "#3b0764",
                    FontFamily = "Sora",
                    FontFamilyAr = "IBM Plex Sans Arabic",
                    HeadingSize = 34,
                    BodySize = 14,
                    HeadingWeight = 800,
                    BorderRadius = 14,
                    BtnRadius = 10,
                    FormWidth = 420,
                    CardPadding = 36,
                    ElementGap = 18,
                    InputHeight = 48,
                    BtnSize = "lg",
                    BgType = "gradient",
                    BgGradientFrom = "#1e1b4b",
                    BgGradientTo = "#0c4a6e",
                    BgGradientDirection = "135deg",
                    ForgotPassword = new(
                        "centered",
                        "Signal Lost?",
                        "Transmit your email for a recovery beacon"
                    ),
                    ResetPassword = new(
                        "centered",
                        "Rekey Access",
                        "Establish new authentication credentials"
                    ),
                }
            ),
            // #14 — Executive Gold
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Executive Gold",
                    Slug = "executive-gold",
                    Desc = "Refined gold-and-navy with executive-level sophistication.",
                    LongDesc =
                        "Executive Gold exudes authority with rich gold accents against deep navy. Cormorant Garamond headings and generous spacing convey premium quality for C-suite platforms.",
                    Category = "corporate",
                    Accent = "#d97706",
                    Industry = "finance",
                    Tags = "[\"gold\",\"executive\",\"luxury\",\"corporate\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 2,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "split-right",
                    Headline = "Executive Access",
                    Subtitle = "Secure login for authorized personnel",
                    ThemeMode = "split",
                    Primary = "#d97706",
                    Secondary = "#b45309",
                    Background = "#fefce8",
                    Surface = "#ffffff",
                    Text = "#1c1917",
                    Muted = "#78716c",
                    Border = "#d6d3d1",
                    Error = "#dc2626",
                    Success = "#15803d",
                    DarkPrimary = "#fbbf24",
                    DarkSecondary = "#f59e0b",
                    DarkBackground = "#1a1510",
                    DarkSurface = "#292118",
                    DarkText = "#fefce8",
                    DarkMuted = "#d6d3d1",
                    DarkBorder = "#44403c",
                    FontFamily = "Source Sans Pro",
                    FontFamilyAr = "Amiri",
                    HeadingFont = "Cormorant Garamond",
                    HeadingSize = 34,
                    BodySize = 15,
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
                        "Account Recovery",
                        "Enter your corporate email for credential reset"
                    ),
                    ResetPassword = new(
                        "centered",
                        "Update Credentials",
                        "Set a new password following security policy"
                    ),
                }
            ),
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
            // ═══════════════════════════════════════════════════════════
            // ADDITIONAL FREE TIER (2 more = 8 total free)
            // ═══════════════════════════════════════════════════════════

            // #21 — Sapphire Dawn
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Sapphire Dawn",
                    Slug = "sapphire-dawn",
                    Desc = "Rich sapphire blues with warm dawn undertones — elegant and balanced.",
                    LongDesc =
                        "Sapphire Dawn pairs deep sapphire accents with warm cream backgrounds for a sophisticated yet welcoming login. The Libre Baskerville headings add editorial gravitas.",
                    Category = "elegant",
                    Accent = "#1d4ed8",
                    Tags = "[\"sapphire\",\"blue\",\"elegant\",\"dawn\"]",
                    IsFree = true,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "split-left",
                    Headline = "Good Morning",
                    Subtitle = "Sign in to start your day",
                    ThemeMode = "split",
                    Primary = "#1d4ed8",
                    Secondary = "#1e40af",
                    Background = "#fefce8",
                    Surface = "#ffffff",
                    Text = "#1e293b",
                    Muted = "#64748b",
                    Border = "#e2e8f0",
                    Error = "#dc2626",
                    Success = "#16a34a",
                    DarkPrimary = "#60a5fa",
                    DarkSecondary = "#3b82f6",
                    DarkBackground = "#0f172a",
                    DarkSurface = "#1e293b",
                    DarkText = "#f1f5f9",
                    DarkMuted = "#94a3b8",
                    DarkBorder = "#334155",
                    FontFamily = "Lato",
                    FontFamilyAr = "Amiri",
                    HeadingFont = "Libre Baskerville",
                    HeadingSize = 30,
                    BodySize = 14,
                    HeadingWeight = 700,
                    BodyWeight = 400,
                    BorderRadius = 8,
                    BtnRadius = 6,
                    FormWidth = 400,
                    CardPadding = 32,
                    ElementGap = 16,
                    InputHeight = 44,
                    BtnSize = "md",
                    ForgotPassword = new(
                        "centered",
                        "Forgot Something?",
                        "Enter your email and we'll sort it out"
                    ),
                    ResetPassword = new(
                        "centered",
                        "Rise Again",
                        "Create a new password for your account"
                    ),
                }
            ),
            // #22 — Nordic Frost
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Nordic Frost",
                    Slug = "nordic-frost",
                    Desc = "Scandinavian minimalism with icy blue-gray tones.",
                    LongDesc =
                        "Nordic Frost embodies Scandinavian design philosophy — clean lines, muted tones, and purposeful whitespace. Every pixel serves a function.",
                    Category = "minimal",
                    Accent = "#64748b",
                    Tags = "[\"nordic\",\"scandinavian\",\"minimal\",\"frost\"]",
                    IsFree = true,
                    HasDark = true,
                    HasA11y = true,
                },
                new ThemeDesign
                {
                    Layout = "centered",
                    Headline = "Välkommen",
                    Subtitle = "Sign in to continue",
                    ThemeMode = "unified",
                    Primary = "#64748b",
                    Secondary = "#475569",
                    Background = "#f8fafc",
                    Surface = "#ffffff",
                    Text = "#0f172a",
                    Muted = "#94a3b8",
                    Border = "#e2e8f0",
                    Error = "#ef4444",
                    Success = "#22c55e",
                    DarkPrimary = "#94a3b8",
                    DarkSecondary = "#64748b",
                    DarkBackground = "#0f172a",
                    DarkSurface = "#1e293b",
                    DarkText = "#e2e8f0",
                    DarkMuted = "#64748b",
                    DarkBorder = "#334155",
                    FontFamily = "Inter",
                    FontFamilyAr = "IBM Plex Sans Arabic",
                    HeadingSize = 24,
                    BodySize = 14,
                    HeadingWeight = 500,
                    BorderRadius = 4,
                    BtnRadius = 2,
                    FormWidth = 360,
                    CardPadding = 24,
                    ElementGap = 12,
                    InputHeight = 40,
                    BtnSize = "md",
                    ForgotPassword = new(
                        "centered",
                        "Reset Access",
                        "We'll send you a recovery email"
                    ),
                    ResetPassword = new("centered", "New Password", "Choose something secure"),
                }
            ),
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
            // ═══════════════════════════════════════════════════════════
            // ADDITIONAL PROFESSIONAL TIER (6 more = 10 total)
            // ═══════════════════════════════════════════════════════════

            // #29 — Copper Forge
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Copper Forge",
                    Slug = "copper-forge",
                    Desc = "Warm copper accents on dark steel — industrial elegance.",
                    LongDesc =
                        "Copper Forge combines the warmth of brushed copper with dark steel backgrounds. Manrope typography provides modern clarity against rich metallic tones.",
                    Category = "corporate",
                    Accent = "#c2410c",
                    Industry = "manufacturing",
                    Tags = "[\"copper\",\"industrial\",\"metallic\",\"forge\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 2,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "split-right",
                    Headline = "Forge Ahead",
                    Subtitle = "Authenticate to access your tools",
                    ThemeMode = "split",
                    Primary = "#ea580c",
                    Secondary = "#c2410c",
                    Background = "#1c1917",
                    Surface = "#292524",
                    Text = "#fafaf9",
                    Muted = "#a8a29e",
                    Border = "#44403c",
                    Error = "#f87171",
                    Success = "#4ade80",
                    DarkPrimary = "#fb923c",
                    DarkSecondary = "#f97316",
                    DarkBackground = "#0c0a09",
                    DarkSurface = "#1c1917",
                    DarkText = "#fafaf9",
                    DarkMuted = "#a8a29e",
                    DarkBorder = "#292524",
                    FontFamily = "Manrope",
                    FontFamilyAr = "Noto Kufi Arabic",
                    HeadingSize = 30,
                    BodySize = 14,
                    HeadingWeight = 700,
                    BorderRadius = 6,
                    BtnRadius = 4,
                    FormWidth = 420,
                    CardPadding = 36,
                    ElementGap = 16,
                    InputHeight = 46,
                    BtnSize = "lg",
                    ForgotPassword = new(
                        "centered",
                        "Lost Your Key?",
                        "Enter your email to reforge your access"
                    ),
                    ResetPassword = new("centered", "Reforge", "Hammer out a new strong password"),
                }
            ),
            // #30 — Cosmic Purple
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Cosmic Purple",
                    Slug = "cosmic-purple",
                    Desc = "Deep space purple with stardust accents — otherworldly.",
                    LongDesc =
                        "Cosmic Purple takes your login to the stars with deep violet backgrounds, shimmering purple gradients, and the modern Urbanist typeface. An experience that feels out of this world.",
                    Category = "creative",
                    Accent = "#7e22ce",
                    Tags = "[\"cosmic\",\"purple\",\"space\",\"stardust\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 2,
                    IsNew = true,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "centered",
                    Headline = "Beyond the Stars",
                    Subtitle = "Authenticate for liftoff",
                    ThemeMode = "unified",
                    Primary = "#a855f7",
                    Secondary = "#7e22ce",
                    Background = "#2e1065",
                    Surface = "#3b0764",
                    Text = "#faf5ff",
                    Muted = "#d8b4fe",
                    Border = "#581c87",
                    Error = "#f87171",
                    Success = "#4ade80",
                    DarkPrimary = "#c084fc",
                    DarkSecondary = "#a855f7",
                    DarkBackground = "#150530",
                    DarkSurface = "#2e1065",
                    DarkText = "#faf5ff",
                    DarkMuted = "#d8b4fe",
                    DarkBorder = "#4c1d95",
                    FontFamily = "Urbanist",
                    FontFamilyAr = "IBM Plex Sans Arabic",
                    HeadingSize = 34,
                    BodySize = 14,
                    HeadingWeight = 800,
                    BorderRadius = 16,
                    BtnRadius = 12,
                    FormWidth = 400,
                    CardPadding = 36,
                    ElementGap = 18,
                    InputHeight = 48,
                    BtnSize = "lg",
                    BgType = "gradient",
                    BgGradientFrom = "#2e1065",
                    BgGradientTo = "#581c87",
                    BgGradientDirection = "180deg",
                    ForgotPassword = new(
                        "centered",
                        "Lost in Space?",
                        "Enter your coordinates to find your way back"
                    ),
                    ResetPassword = new(
                        "centered",
                        "Relaunch",
                        "Set new launch codes for your account"
                    ),
                }
            ),
            // #31 — Sage & Stone
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Sage & Stone",
                    Slug = "sage-and-stone",
                    Desc = "Muted sage green with warm stone neutrals — grounded and calm.",
                    LongDesc =
                        "Sage & Stone pairs soft sage greens with warm stone grays for a login that feels organic and grounded. The Newsreader typeface adds editorial warmth.",
                    Category = "nature",
                    Accent = "#65a30d",
                    Tags = "[\"sage\",\"stone\",\"natural\",\"grounded\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 2,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "split-right",
                    Headline = "Ground Yourself",
                    Subtitle = "Sign in to find your center",
                    ThemeMode = "split",
                    Primary = "#65a30d",
                    Secondary = "#4d7c0f",
                    Background = "#fefdf5",
                    Surface = "#ffffff",
                    Text = "#292524",
                    Muted = "#78716c",
                    Border = "#d6d3d1",
                    Error = "#dc2626",
                    Success = "#16a34a",
                    DarkPrimary = "#a3e635",
                    DarkSecondary = "#84cc16",
                    DarkBackground = "#1a1a14",
                    DarkSurface = "#292920",
                    DarkText = "#fafaf5",
                    DarkMuted = "#a8a29e",
                    DarkBorder = "#44403c",
                    FontFamily = "Newsreader",
                    FontFamilyAr = "Amiri",
                    HeadingSize = 28,
                    BodySize = 15,
                    HeadingWeight = 600,
                    BorderRadius = 8,
                    BtnRadius = 6,
                    FormWidth = 400,
                    CardPadding = 32,
                    ElementGap = 16,
                    InputHeight = 44,
                    BtnSize = "md",
                    ForgotPassword = new(
                        "centered",
                        "Find Your Path",
                        "Enter your email for a gentle nudge back"
                    ),
                    ResetPassword = new("centered", "Plant New Roots", "Set a strong new password"),
                }
            ),
            // #32 — Matrix Code
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Matrix Code",
                    Slug = "matrix-code",
                    Desc = "Classic terminal green on black — retro hacker aesthetics.",
                    LongDesc =
                        "Matrix Code channels 90s hacker culture with phosphor-green text on pure black. Fira Code monospace typography completes the retro-futuristic aesthetic.",
                    Category = "dark",
                    Accent = "#22c55e",
                    Tags = "[\"matrix\",\"hacker\",\"terminal\",\"retro\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 2,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "centered",
                    Headline = "Follow the White Rabbit",
                    Subtitle = "Enter the system",
                    ThemeMode = "unified",
                    Primary = "#22c55e",
                    Secondary = "#16a34a",
                    Background = "#000000",
                    Surface = "#0a0a0a",
                    Text = "#22c55e",
                    Muted = "#166534",
                    Border = "#14532d",
                    Error = "#ef4444",
                    Success = "#22c55e",
                    DarkPrimary = "#4ade80",
                    DarkSecondary = "#22c55e",
                    DarkBackground = "#000000",
                    DarkSurface = "#050505",
                    DarkText = "#4ade80",
                    DarkMuted = "#166534",
                    DarkBorder = "#14532d",
                    FontFamily = "Fira Code",
                    FontFamilyAr = "Cairo",
                    HeadingSize = 24,
                    BodySize = 13,
                    HeadingWeight = 700,
                    BorderRadius = 0,
                    BtnRadius = 0,
                    FormWidth = 420,
                    CardPadding = 32,
                    ElementGap = 14,
                    InputHeight = 42,
                    BtnSize = "md",
                    ForgotPassword = new(
                        "centered",
                        "Memory Leak?",
                        "// input email to receive reset token"
                    ),
                    ResetPassword = new(
                        "centered",
                        "Reboot Identity",
                        "// set new access credentials"
                    ),
                }
            ),
            // #33 — Ivory Tower
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Ivory Tower",
                    Slug = "ivory-tower",
                    Desc = "Warm ivory backgrounds with deep navy text — academic elegance.",
                    LongDesc =
                        "Ivory Tower brings academic prestige with warm ivory tones, deep navy accents, and the classic Spectral typeface. Designed for universities, research institutions, and think tanks.",
                    Category = "corporate",
                    Accent = "#1e3a5f",
                    Industry = "education",
                    Tags = "[\"ivory\",\"academic\",\"navy\",\"classic\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 2,
                    HasDark = true,
                    HasA11y = true,
                },
                new ThemeDesign
                {
                    Layout = "split-left",
                    Headline = "Halls of Knowledge",
                    Subtitle = "Sign in to your academic portal",
                    ThemeMode = "split",
                    Primary = "#1e3a5f",
                    Secondary = "#1e40af",
                    Background = "#faf8f5",
                    Surface = "#ffffff",
                    Text = "#1c1917",
                    Muted = "#78716c",
                    Border = "#d6d3d1",
                    Error = "#dc2626",
                    Success = "#16a34a",
                    DarkPrimary = "#93c5fd",
                    DarkSecondary = "#60a5fa",
                    DarkBackground = "#0c1929",
                    DarkSurface = "#162d4a",
                    DarkText = "#f5f0eb",
                    DarkMuted = "#94a3b8",
                    DarkBorder = "#1e3a5f",
                    FontFamily = "Source Sans Pro",
                    FontFamilyAr = "Noto Kufi Arabic",
                    HeadingFont = "Spectral",
                    HeadingSize = 30,
                    BodySize = 15,
                    HeadingWeight = 600,
                    BodyWeight = 400,
                    BorderRadius = 6,
                    BtnRadius = 4,
                    FormWidth = 420,
                    CardPadding = 36,
                    ElementGap = 16,
                    InputHeight = 46,
                    BtnSize = "md",
                    ForgotPassword = new(
                        "centered",
                        "Forgot Credentials?",
                        "Enter your institutional email"
                    ),
                    ResetPassword = new(
                        "centered",
                        "Reset Credentials",
                        "Create a new secure password"
                    ),
                }
            ),
            // #34 — Coral Sunset
            Build(
                ref order,
                now,
                new ThemeMeta
                {
                    Name = "Coral Sunset",
                    Slug = "coral-sunset",
                    Desc = "Vibrant coral-pink with peach undertones — warm and inviting.",
                    LongDesc =
                        "Coral Sunset captures golden-hour warmth with vivid coral accents and soft peach backgrounds. The rounded Varela Round typeface adds friendly approachability.",
                    Category = "creative",
                    Accent = "#f43f5e",
                    Tags = "[\"coral\",\"sunset\",\"warm\",\"vibrant\"]",
                    IsFree = false,
                    PricingType = ThemePricingType.EditionGated,
                    MinTier = 2,
                    HasDark = true,
                },
                new ThemeDesign
                {
                    Layout = "split-right",
                    Headline = "Golden Hour",
                    Subtitle = "Sign in to brighten your day",
                    ThemeMode = "split",
                    Primary = "#f43f5e",
                    Secondary = "#e11d48",
                    Background = "#fff1f2",
                    Surface = "#ffffff",
                    Text = "#1c1917",
                    Muted = "#a8a29e",
                    Border = "#fecdd3",
                    Error = "#dc2626",
                    Success = "#16a34a",
                    DarkPrimary = "#fb7185",
                    DarkSecondary = "#f43f5e",
                    DarkBackground = "#1a0a0e",
                    DarkSurface = "#2d1520",
                    DarkText = "#fff1f2",
                    DarkMuted = "#fda4af",
                    DarkBorder = "#4c0519",
                    FontFamily = "Varela Round",
                    FontFamilyAr = "Almarai",
                    HeadingSize = 30,
                    BodySize = 14,
                    HeadingWeight = 700,
                    BorderRadius = 18,
                    BtnRadius = 14,
                    FormWidth = 400,
                    CardPadding = 32,
                    ElementGap = 16,
                    InputHeight = 46,
                    BtnSize = "md",
                    BgType = "gradient",
                    BgGradientFrom = "#fff1f2",
                    BgGradientTo = "#fef3c7",
                    BgGradientDirection = "135deg",
                    ForgotPassword = new(
                        "centered",
                        "Catch the Sun",
                        "Enter your email for a recovery link"
                    ),
                    ResetPassword = new(
                        "centered",
                        "New Horizon",
                        "Set a fresh password to continue"
                    ),
                }
            ),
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
        };
    }

    // ── Helper: Build a LoginTheme entity from meta + design ──
    private static LoginTheme Build(ref int order, DateTime now, ThemeMeta m, ThemeDesign d)
    {
        return new LoginTheme
        {
            Id = Guid.NewGuid(),
            Name = m.Name,
            Slug = m.Slug,
            Description = m.Desc,
            LongDescription = m.LongDesc,
            AuthorName = "SCRIPE Design Team",
            Version = "2.0.0",
            Category = m.Category,
            TargetIndustry = m.Industry,
            AccentColor = m.Accent,
            ThemeDataJson = BuildFullThemeJson(d),
            ThemeSchemaVersion = 1,
            IsFree = m.IsFree,
            PricingType = m.PricingType,
            MinTierLevel = m.MinTier,
            IsAlsoBuyable = m.IsAlsoBuyable,
            Price = m.Price,
            PriceCurrency = m.Price.HasValue ? "USD" : null,
            DisplayOrder = order++,
            IsFeatured = m.IsFeatured,
            IsNew = m.IsNew,
            CompatibleLayouts = "*",
            HasDarkMode = m.HasDark,
            HasAccessibilityPreset = m.HasA11y,
            HasContentBlocks = false,
            IsSystem = true,
            IsActive = true,
            PublishedAt = now,
            TagsJson = m.Tags,
        };
    }

    // ── Meta record (non-design fields) ──
    private sealed record ThemeMeta
    {
        public string Name { get; init; } = "";
        public string Slug { get; init; } = "";
        public string Desc { get; init; } = "";
        public string LongDesc { get; init; } = "";
        public string Category { get; init; } = "minimal";
        public string? Industry { get; init; }
        public string Accent { get; init; } = "#3b82f6";
        public string Tags { get; init; } = "[]";
        public bool IsFree { get; init; } = true;
        public ThemePricingType PricingType { get; init; } = ThemePricingType.Free;
        public int MinTier { get; init; } = 0;
        public bool IsAlsoBuyable { get; init; } = false;
        public decimal? Price { get; init; }
        public bool IsFeatured { get; init; } = false;
        public bool IsNew { get; init; } = false;
        public bool HasDark { get; init; } = true;
        public bool HasA11y { get; init; } = false;
    }

    // ── Per-page override ──
    private sealed record PageOverride(string Layout, string Headline, string Subtitle);

    // ── Full design record ──
    private sealed record ThemeDesign
    {
        public string Layout { get; init; } = "split-right";
        public string Headline { get; init; } = "";
        public string Subtitle { get; init; } = "";
        public string CopyrightText { get; init; } = "";
        public string ThemeMode { get; init; } = "split";

        // Light Palette
        public string Primary { get; init; } = "#3b82f6";
        public string Secondary { get; init; } = "#64748b";
        public string Background { get; init; } = "#ffffff";
        public string Surface { get; init; } = "#f8fafc";
        public string Text { get; init; } = "#0f172a";
        public string Muted { get; init; } = "#64748b";
        public string Border { get; init; } = "#e2e8f0";
        public string Error { get; init; } = "#ef4444";
        public string Success { get; init; } = "#22c55e";

        // Dark Palette
        public string DarkPrimary { get; init; } = "";
        public string DarkSecondary { get; init; } = "";
        public string DarkBackground { get; init; } = "#0f172a";
        public string DarkSurface { get; init; } = "#1e293b";
        public string DarkText { get; init; } = "#f8fafc";
        public string DarkMuted { get; init; } = "#94a3b8";
        public string DarkBorder { get; init; } = "#334155";
        public string DarkError { get; init; } = "#f87171";
        public string DarkSuccess { get; init; } = "#4ade80";

        // Typography
        public string FontFamily { get; init; } = "Inter";
        public string FontFamilyAr { get; init; } = "Cairo";
        public string HeadingFont { get; init; } = "";
        public int HeadingSize { get; init; } = 28;
        public int BodySize { get; init; } = 14;
        public int HeadingWeight { get; init; } = 700;
        public int BodyWeight { get; init; } = 400;

        // Background
        public string BgType { get; init; } = "solid";
        public string BgGradientDirection { get; init; } = "135deg";
        public string BgGradientFrom { get; init; } = "";
        public string BgGradientTo { get; init; } = "";
        public string BgImageUrl { get; init; } = "";
        public bool BgOverlayEnabled { get; init; } = false;
        public string BgOverlayColor { get; init; } = "rgba(0,0,0,0.5)";
        public double BgOverlayOpacity { get; init; } = 0.5;
        public int BgBlur { get; init; } = 0;

        // Dark Background
        public string DarkBgType { get; init; } = "solid";
        public string DarkBgGradientFrom { get; init; } = "";
        public string DarkBgGradientTo { get; init; } = "";

        // Spacing
        public int BorderRadius { get; init; } = 12;
        public int BtnRadius { get; init; } = 8;
        public int FormWidth { get; init; } = 400;
        public int CardPadding { get; init; } = 32;
        public int ElementGap { get; init; } = 16;
        public int InputHeight { get; init; } = 44;
        public string BtnSize { get; init; } = "md";

        // Custom CSS
        public string CustomCss { get; init; } = "";

        // Per-page overrides
        public PageOverride? ForgotPassword { get; init; }
        public PageOverride? ResetPassword { get; init; }
    }

    /// <summary>
    /// Builds rich ThemeDataJson with 50+ tokens + per-page overrides.
    /// </summary>
    private static string BuildFullThemeJson(ThemeDesign d)
    {
        var darkPrimary = string.IsNullOrEmpty(d.DarkPrimary) ? d.Primary : d.DarkPrimary;
        var darkSecondary = string.IsNullOrEmpty(d.DarkSecondary) ? d.Secondary : d.DarkSecondary;
        var headingFont = string.IsNullOrEmpty(d.HeadingFont) ? d.FontFamily : d.HeadingFont;
        var bgGradient =
            d.BgType == "gradient"
                ? $"linear-gradient({d.BgGradientDirection}, {d.BgGradientFrom}, {d.BgGradientTo})"
                : "";
        var darkBgGradient =
            d.DarkBgType == "gradient" && !string.IsNullOrEmpty(d.DarkBgGradientFrom)
                ? $"linear-gradient({d.BgGradientDirection}, {d.DarkBgGradientFrom}, {d.DarkBgGradientTo})"
                : "";
        var css = d.CustomCss.Replace("\"", "\\\"").Replace("\n", "\\n");

        // Build pages JSON
        var pagesJson = "";
        if (d.ForgotPassword != null || d.ResetPassword != null)
        {
            var parts = new List<string>();
            if (d.ForgotPassword is { } fp)
                parts.Add(
                    $$"""
                        "forgot-password": { "layout": "{{fp.Layout}}", "headline": "{{fp.Headline}}", "subtitle": "{{fp.Subtitle}}" }
                    """
                );
            if (d.ResetPassword is { } rp)
                parts.Add(
                    $$"""
                        "reset-password": { "layout": "{{rp.Layout}}", "headline": "{{rp.Headline}}", "subtitle": "{{rp.Subtitle}}" }
                    """
                );
            pagesJson = $$"""
                    ,
                    "pages": {
                        {{string.Join(",\n            ", parts)}}
                    }
                """;
        }

        return $$"""
            {
                "_schemaVersion": 1,
                "layout": "{{d.Layout}}",
                "headline": "{{d.Headline}}",
                "subtitle": "{{d.Subtitle}}",
                "copyrightText": "{{d.CopyrightText}}",
                "themeMode": "{{d.ThemeMode}}",
                "bgType": "{{d.BgType}}",
                "bgGradientDirection": "{{d.BgGradientDirection}}",
                "bgGradientFrom": "{{d.BgGradientFrom}}",
                "bgGradientTo": "{{d.BgGradientTo}}",
                "bgOverlayEnabled": {{d.BgOverlayEnabled.ToString().ToLower()}},
                "bgOverlayColor": "{{d.BgOverlayColor}}",
                "bgBlur": {{d.BgBlur}},
                "formWidth": {{d.FormWidth}},
                "cardPadding": {{d.CardPadding}},
                "elementGap": {{d.ElementGap}},
                "inputHeight": {{d.InputHeight}},
                "btnSize": "{{d.BtnSize}}",
                "customCss": "{{css}}",
                "colors": {
                    "primary": "{{d.Primary}}",
                    "background": "{{d.Background}}",
                    "text": "{{d.Text}}",
                    "surface": "{{d.Surface}}",
                    "muted": "{{d.Muted}}",
                    "border": "{{d.Border}}",
                    "secondary": "{{d.Secondary}}",
                    "error": "{{d.Error}}",
                    "success": "{{d.Success}}"
                },
                "typography": {
                    "fontFamily": "{{d.FontFamily}}",
                    "headingFont": "{{headingFont}}",
                    "bodySize": {{d.BodySize}},
                    "headingSize": {{d.HeadingSize}}
                },
                "spacing": {
                    "borderRadius": {{d.BorderRadius}},
                    "btnRadius": {{d.BtnRadius}},
                    "formWidth": {{d.FormWidth}},
                    "cardPadding": {{d.CardPadding}},
                    "elementGap": {{d.ElementGap}},
                    "inputHeight": {{d.InputHeight}}
                },
                "tokens": {
                    "color.primary": "{{d.Primary}}",
                    "color.secondary": "{{d.Secondary}}",
                    "color.background": "{{d.Background}}",
                    "color.surface": "{{d.Surface}}",
                    "color.text": "{{d.Text}}",
                    "color.textMuted": "{{d.Muted}}",
                    "color.border": "{{d.Border}}",
                    "color.error": "{{d.Error}}",
                    "color.success": "{{d.Success}}",
                    "dark.color.primary": "{{darkPrimary}}",
                    "dark.color.secondary": "{{darkSecondary}}",
                    "dark.color.background": "{{d.DarkBackground}}",
                    "dark.color.surface": "{{d.DarkSurface}}",
                    "dark.color.text": "{{d.DarkText}}",
                    "dark.color.textMuted": "{{d.DarkMuted}}",
                    "dark.color.border": "{{d.DarkBorder}}",
                    "dark.color.error": "{{d.DarkError}}",
                    "dark.color.success": "{{d.DarkSuccess}}",
                    "font.body": "{{d.FontFamily}}",
                    "font.bodyAr": "{{d.FontFamilyAr}}",
                    "font.heading": "{{headingFont}}",
                    "font.size.headline": "{{d.HeadingSize}}px",
                    "font.size.subtitle": "{{d.BodySize}}px",
                    "font.weight.heading": "{{d.HeadingWeight}}",
                    "font.weight.body": "{{d.BodyWeight}}",
                    "radius.card": "{{d.BorderRadius}}px",
                    "radius.button": "{{d.BtnRadius}}px",
                    "spacing.formWidth": "{{d.FormWidth}}",
                    "spacing.cardPadding": "{{d.CardPadding}}",
                    "spacing.elementGap": "{{d.ElementGap}}",
                    "spacing.inputHeight": "{{d.InputHeight}}",
                    "bg.image": "{{d.BgImageUrl}}",
                    "bg.gradient": "{{bgGradient}}",
                    "dark.bg.gradient": "{{darkBgGradient}}",
                    "overlay.opacity": "{{d.BgOverlayOpacity.ToString(
                System.Globalization.CultureInfo.InvariantCulture
            )}}",
                    "overlay.color": "{{d.BgOverlayColor}}"
                }{{pagesJson}}
            }
            """;
    }
}
