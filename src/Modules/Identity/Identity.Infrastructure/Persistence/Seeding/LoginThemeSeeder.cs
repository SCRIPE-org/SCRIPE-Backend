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
        CancellationToken ct = default)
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

        return new List<LoginTheme>
        {
            // ─── FREE THEMES ────────────────────────────────────────

            new()
            {
                Id = Guid.NewGuid(),
                Name = "NEXORA Default",
                Slug = "nexora-default",
                Description = "The official NEXORA login theme — clean, professional, and universally accessible.",
                LongDescription = "The default NEXORA theme provides a polished, professional login experience with excellent readability and WCAG AA compliance. Perfect for organizations that want a clean, trustworthy appearance.",
                AuthorName = "NEXORA Design Team",
                Version = "1.0.0",
                Category = "minimal",
                AccentColor = "#3b82f6",
                ThemeDataJson = BuildThemeJson("#3b82f6", "#ffffff", "#0f172a", "#f8fafc", "#64748b", "#e2e8f0", "#2563eb", "#ef4444", "#22c55e", "Inter", "split-right"),
                ThemeSchemaVersion = 1,
                IsFree = true,
                DisplayOrder = 0,
                IsFeatured = true,
                IsNew = false,
                CompatibleLayouts = "*",
                HasDarkMode = true,
                HasAccessibilityPreset = true,
                HasContentBlocks = false,
                IsSystem = true,
                IsActive = true,
                PublishedAt = now,
                TagsJson = "[\"default\",\"professional\",\"accessible\",\"minimal\"]",
            },
            new()
            {
                Id = Guid.NewGuid(),
                Name = "Corporate Blue",
                Slug = "corporate-blue",
                Description = "A solid corporate theme with navy tones — ideal for finance and enterprise organizations.",
                LongDescription = "Corporate Blue delivers a trustworthy, executive-level login page with deep navy and slate tones. Designed specifically for financial institutions, law firms, and enterprise environments where professionalism is paramount.",
                AuthorName = "NEXORA Design Team",
                Version = "1.0.0",
                Category = "corporate",
                TargetIndustry = "finance",
                AccentColor = "#1e3a5f",
                ThemeDataJson = BuildThemeJson("#1e3a5f", "#ffffff", "#0f172a", "#f1f5f9", "#475569", "#cbd5e1", "#1e40af", "#dc2626", "#16a34a", "Inter", "split-right"),
                ThemeSchemaVersion = 1,
                IsFree = true,
                DisplayOrder = 1,
                IsFeatured = true,
                CompatibleLayouts = "*",
                HasDarkMode = true,
                HasAccessibilityPreset = true,
                IsSystem = true,
                IsActive = true,
                PublishedAt = now,
                TagsJson = "[\"corporate\",\"professional\",\"finance\",\"navy\"]",
            },
            new()
            {
                Id = Guid.NewGuid(),
                Name = "Clean Slate",
                Slug = "clean-slate",
                Description = "Minimalist gray-scale theme with generous whitespace — lets your brand speak for itself.",
                AuthorName = "NEXORA Design Team",
                Version = "1.0.0",
                Category = "minimal",
                AccentColor = "#6b7280",
                ThemeDataJson = BuildThemeJson("#6b7280", "#ffffff", "#111827", "#f9fafb", "#9ca3af", "#e5e7eb", "#4b5563", "#ef4444", "#22c55e", "Inter", "centered"),
                ThemeSchemaVersion = 1,
                IsFree = true,
                DisplayOrder = 2,
                CompatibleLayouts = "*",
                HasDarkMode = true,
                HasAccessibilityPreset = true,
                IsSystem = true,
                IsActive = true,
                PublishedAt = now,
                TagsJson = "[\"minimal\",\"clean\",\"whitespace\",\"modern\"]",
            },
            new()
            {
                Id = Guid.NewGuid(),
                Name = "Midnight",
                Slug = "midnight",
                Description = "Bold dark theme with purple and cyan accents — a striking first impression for tech companies.",
                AuthorName = "NEXORA Design Team",
                Version = "1.0.0",
                Category = "creative",
                TargetIndustry = "tech",
                AccentColor = "#8b5cf6",
                ThemeDataJson = BuildThemeJson("#8b5cf6", "#0f0a1a", "#f8fafc", "#1a1025", "#a78bfa", "#2e1f4d", "#06b6d4", "#f87171", "#4ade80", "Inter", "immersive"),
                ThemeSchemaVersion = 1,
                IsFree = true,
                DisplayOrder = 3,
                IsFeatured = true,
                CompatibleLayouts = "immersive,overlay,fullscreen",
                HasDarkMode = true,
                HasAccessibilityPreset = false,
                IsSystem = true,
                IsActive = true,
                PublishedAt = now,
                TagsJson = "[\"dark\",\"creative\",\"tech\",\"purple\",\"bold\"]",
            },

            // ─── STARTER THEMES ─────────────────────────────────────

            new()
            {
                Id = Guid.NewGuid(),
                Name = "Ocean Breeze",
                Slug = "ocean-breeze",
                Description = "Calming teal gradients with a glass-morphism layout — refreshing and modern.",
                AuthorName = "NEXORA Design Team",
                Version = "1.0.0",
                Category = "creative",
                AccentColor = "#14b8a6",
                ThemeDataJson = BuildThemeJson("#14b8a6", "#ffffff", "#0f172a", "#f0fdfa", "#5eead4", "#ccfbf1", "#0891b2", "#ef4444", "#22c55e", "Plus Jakarta Sans", "glass-morphism"),
                ThemeSchemaVersion = 1,
                IsFree = false,
                PricingType = ThemePricingType.EditionGated,
                MinTierLevel = 1,
                DisplayOrder = 4,
                IsNew = true,
                CompatibleLayouts = "glass-morphism,split-right,overlay",
                HasDarkMode = true,
                IsSystem = true,
                IsActive = true,
                PublishedAt = now,
                TagsJson = "[\"creative\",\"teal\",\"gradient\",\"modern\",\"glass\"]",
            },
            new()
            {
                Id = Guid.NewGuid(),
                Name = "Sunset Glow",
                Slug = "sunset-glow",
                Description = "Warm orange-to-pink gradient theme — energetic and attention-grabbing.",
                AuthorName = "NEXORA Design Team",
                Version = "1.0.0",
                Category = "creative",
                AccentColor = "#f97316",
                ThemeDataJson = BuildThemeJson("#f97316", "#fffbeb", "#1c1917", "#fef3c7", "#fb923c", "#fed7aa", "#ec4899", "#ef4444", "#22c55e", "Plus Jakarta Sans", "gradient-wave"),
                ThemeSchemaVersion = 1,
                IsFree = false,
                PricingType = ThemePricingType.EditionGated,
                MinTierLevel = 1,
                DisplayOrder = 5,
                IsNew = true,
                CompatibleLayouts = "gradient-wave,split-left,overlay",
                HasDarkMode = false,
                IsSystem = true,
                IsActive = true,
                PublishedAt = now,
                TagsJson = "[\"creative\",\"warm\",\"orange\",\"pink\",\"gradient\"]",
            },
            new()
            {
                Id = Guid.NewGuid(),
                Name = "Healthcare Pro",
                Slug = "healthcare-pro",
                Description = "Professional healthcare-focused theme with calming teal tones and full accessibility.",
                AuthorName = "NEXORA Design Team",
                Version = "1.0.0",
                Category = "corporate",
                TargetIndustry = "healthcare",
                AccentColor = "#0d9488",
                ThemeDataJson = BuildThemeJson("#0d9488", "#ffffff", "#0f172a", "#f0fdfa", "#2dd4bf", "#ccfbf1", "#0ea5e9", "#ef4444", "#22c55e", "Inter", "split-left"),
                ThemeSchemaVersion = 1,
                IsFree = false,
                PricingType = ThemePricingType.EditionGated,
                MinTierLevel = 1,
                DisplayOrder = 6,
                CompatibleLayouts = "*",
                HasDarkMode = true,
                HasAccessibilityPreset = true,
                IsSystem = true,
                IsActive = true,
                PublishedAt = now,
                TagsJson = "[\"healthcare\",\"professional\",\"accessible\",\"teal\"]",
            },

            // ─── PROFESSIONAL THEMES ────────────────────────────────

            new()
            {
                Id = Guid.NewGuid(),
                Name = "Enterprise Slate",
                Slug = "enterprise-slate",
                Description = "Sophisticated slate and white theme for enterprise organizations — magazine-style layout.",
                AuthorName = "NEXORA Design Team",
                Version = "1.0.0",
                Category = "corporate",
                TargetIndustry = "finance",
                AccentColor = "#475569",
                ThemeDataJson = BuildThemeJson("#475569", "#ffffff", "#0f172a", "#f8fafc", "#94a3b8", "#e2e8f0", "#3b82f6", "#ef4444", "#22c55e", "Inter", "magazine"),
                ThemeSchemaVersion = 1,
                IsFree = false,
                PricingType = ThemePricingType.EditionGated,
                MinTierLevel = 2,
                DisplayOrder = 7,
                CompatibleLayouts = "magazine,split-right,centered",
                HasDarkMode = true,
                HasAccessibilityPreset = true,
                IsSystem = true,
                IsActive = true,
                PublishedAt = now,
                TagsJson = "[\"enterprise\",\"corporate\",\"slate\",\"professional\"]",
            },
            new()
            {
                Id = Guid.NewGuid(),
                Name = "Neon Pulse",
                Slug = "neon-pulse",
                Description = "Electric neon green on dark — a cyberpunk-inspired theme for tech-forward brands.",
                AuthorName = "NEXORA Design Team",
                Version = "1.0.0",
                Category = "creative",
                TargetIndustry = "tech",
                AccentColor = "#22c55e",
                ThemeDataJson = BuildThemeJson("#22c55e", "#0a0a0a", "#f0fdf4", "#141414", "#4ade80", "#1c1c1c", "#06b6d4", "#f87171", "#22c55e", "JetBrains Mono", "overlay"),
                ThemeSchemaVersion = 1,
                IsFree = false,
                PricingType = ThemePricingType.EditionGated,
                MinTierLevel = 2,
                DisplayOrder = 8,
                IsFeatured = true,
                CompatibleLayouts = "overlay,immersive,fullscreen",
                HasDarkMode = true,
                HasAccessibilityPreset = false,
                IsSystem = true,
                IsActive = true,
                PublishedAt = now,
                TagsJson = "[\"neon\",\"dark\",\"tech\",\"cyberpunk\",\"creative\"]",
            },
            new()
            {
                Id = Guid.NewGuid(),
                Name = "Executive Gold",
                Slug = "executive-gold",
                Description = "Luxurious gold and charcoal theme — premium and distinguished.",
                AuthorName = "NEXORA Design Team",
                Version = "1.0.0",
                Category = "corporate",
                AccentColor = "#d97706",
                ThemeDataJson = BuildThemeJson("#d97706", "#1c1917", "#fef3c7", "#292524", "#fbbf24", "#44403c", "#f59e0b", "#ef4444", "#22c55e", "Playfair Display", "split-right"),
                ThemeSchemaVersion = 1,
                IsFree = false,
                PricingType = ThemePricingType.EditionGated,
                MinTierLevel = 2,
                DisplayOrder = 9,
                CompatibleLayouts = "*",
                HasDarkMode = true,
                HasAccessibilityPreset = true,
                IsSystem = true,
                IsActive = true,
                PublishedAt = now,
                TagsJson = "[\"luxury\",\"gold\",\"executive\",\"premium\",\"dark\"]",
            },

            // ─── ENTERPRISE THEMES ──────────────────────────────────

            new()
            {
                Id = Guid.NewGuid(),
                Name = "Government Secure",
                Slug = "government-secure",
                Description = "Secure, accessible theme for government and public sector — fully WCAG compliant.",
                AuthorName = "NEXORA Design Team",
                Version = "1.0.0",
                Category = "corporate",
                TargetIndustry = "government",
                AccentColor = "#1e3a5f",
                ThemeDataJson = BuildThemeJson("#1e3a5f", "#ffffff", "#1e293b", "#f8fafc", "#475569", "#e2e8f0", "#2563eb", "#dc2626", "#16a34a", "Inter", "centered"),
                ThemeSchemaVersion = 1,
                IsFree = false,
                PricingType = ThemePricingType.EditionGated,
                MinTierLevel = 3,
                DisplayOrder = 10,
                CompatibleLayouts = "centered,split-right",
                HasDarkMode = true,
                HasAccessibilityPreset = true,
                HasContentBlocks = true,
                IsSystem = true,
                IsActive = true,
                PublishedAt = now,
                TagsJson = "[\"government\",\"secure\",\"accessible\",\"wcag\",\"public-sector\"]",
            },
            new()
            {
                Id = Guid.NewGuid(),
                Name = "Cinematic",
                Slug = "cinematic",
                Description = "Film noir-inspired theme with dramatic contrast — a theatrical login experience.",
                AuthorName = "NEXORA Design Team",
                Version = "1.0.0",
                Category = "creative",
                AccentColor = "#a3a3a3",
                ThemeDataJson = BuildThemeJson("#a3a3a3", "#0a0a0a", "#fafafa", "#171717", "#737373", "#262626", "#e5e5e5", "#f87171", "#4ade80", "Playfair Display", "mosaic"),
                ThemeSchemaVersion = 1,
                IsFree = false,
                PricingType = ThemePricingType.EditionGated,
                MinTierLevel = 3,
                DisplayOrder = 11,
                CompatibleLayouts = "mosaic,immersive,overlay",
                HasDarkMode = true,
                HasAccessibilityPreset = false,
                IsSystem = true,
                IsActive = true,
                PublishedAt = now,
                TagsJson = "[\"cinematic\",\"noir\",\"dramatic\",\"creative\",\"dark\"]",
            },
        };
    }

    /// <summary>
    /// Builds a minimal ThemeDataJson with core design tokens.
    /// </summary>
    private static string BuildThemeJson(
        string primary, string background, string text, string surface,
        string muted, string border, string secondary, string error, string success,
        string fontFamily, string layout)
    {
        return $$"""
        {
            "_schemaVersion": 1,
            "layout": "{{layout}}",
            "colors": {
                "primary": "{{primary}}",
                "background": "{{background}}",
                "text": "{{text}}",
                "surface": "{{surface}}",
                "muted": "{{muted}}",
                "border": "{{border}}",
                "secondary": "{{secondary}}",
                "error": "{{error}}",
                "success": "{{success}}"
            },
            "typography": {
                "fontFamily": "{{fontFamily}}",
                "headingFont": "{{fontFamily}}",
                "bodySize": 14,
                "headingSize": 28
            },
            "spacing": {
                "borderRadius": 12,
                "formWidth": 400,
                "cardPadding": 32
            }
        }
        """;
    }
}
