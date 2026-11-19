using Identity.Domain.Entities;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Additional Free-tier login marketplace theme definitions.
/// </summary>
public static partial class LoginThemeSeeder
{
    private static void AddAdditionalFreeThemes(
        List<LoginTheme> themes,
        ref int order,
        DateTime now
    )
    {
        themes.AddRange([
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
        ]);
    }
}
