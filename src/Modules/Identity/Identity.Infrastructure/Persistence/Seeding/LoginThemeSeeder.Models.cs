using Identity.Domain.Enums;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Internal theme metadata, page override, and token design records for login theme seeding.
/// </summary>
public static partial class LoginThemeSeeder
{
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
}
