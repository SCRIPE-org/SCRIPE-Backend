using Identity.Domain.Entities;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Dashboard preset definitions for Emerald Forest and Royal Violet layouts.
/// </summary>
public static partial class DashboardPresetSeeder
{
    private static void AddEmeraldAndVioletPresets(List<DashboardPreset> presets, ref int order, DateTime now)
    {
        presets.AddRange(
            [
            // ═══════════════════════════════════════════════════════════
            // #5 — Emerald Fresh
            // ═══════════════════════════════════════════════════════════
            Create(
                ref order,
                now,
                name: "Emerald Fresh",
                slug: "emerald-fresh",
                description: "Vibrant green tones with mint backgrounds, pill-shaped buttons, and friendly rounded elements — energizing and modern.",
                category: "nature",
                accent: "#059669",
                tags: """["green","emerald","nature","fresh"]""",
                themeData: """
{
  "colorTheme": "emerald",
  "secondaryColorTheme": "teal",
  "lightBackgroundTheme": "mint",
  "darkBackgroundTheme": "forest",
  "shadowIntensity": "moderate",
  "gradientDirection": "to-br",
  "lightGradientTheme": "meadow",
  "darkGradientTheme": "dark-forest",
  "customPrimaryColor": "",
  "customSecondaryColor": "",
  "customLightBgColor": "",
  "customDarkBgColor": "",
  "activePalette": "",
  "backgroundMode": "preset",
  "gradientStartColor": "",
  "gradientEndColor": "",
  "layoutTemplate": "nexus",
  "cardStyle": "elevated",
  "animationLevel": "moderate",
  "fontSize": "medium",
  "showDetailPanel": true,
  "borderRadius": "large",
  "sidebarPosition": "left",
  "headerStyle": "default",
  "sidebarStyle": "default",
  "buttonStyle": "extra-round",
  "navigationStyle": "pills",
  "spacingSize": "comfortable",
  "iconStyle": "outline",
  "inputStyle": "rounded",
  "tableStyle": "striped",
  "badgeStyle": "pill",
  "avatarStyle": "default",
  "logoType": "sparkles",
  "logoAnimation": "none",
  "logoSize": "lg",
  "logoText": "EF",
  "showBreadcrumbs": true,
  "showUserAvatar": true,
  "showNotifications": false,
  "compactMode": false,
  "highContrast": false,
  "reducedMotion": false,
  "stickyHeader": true,
  "collapsibleSidebar": true,
  "showFooter": true,
  "autoSave": true,
  "showLogo": true,
  "formStyle": "spacious",
  "loadingStyle": "wave",
  "tooltipStyle": "rounded",
  "modalStyle": "centered",
  "treeStyle": "organic",
  "datePickerStyle": "modern",
  "calendarStyle": "modern",
  "selectStyle": "default",
  "switchStyle": "ios",
  "checkboxStyle": "default",
  "radioStyle": "default",
  "toastStyle": "modern",
  "showToastIcons": true,
  "toastDuration": 1000,
  "hoverEffectType": "scale",
  "hoverEffectIntensity": "small"
}
"""
            ),
            // ═══════════════════════════════════════════════════════════
            // #6 — Midnight Violet
            // ═══════════════════════════════════════════════════════════
            Create(
                ref order,
                now,
                name: "Midnight Violet",
                slug: "midnight-violet",
                description: "Deep purple dark theme with glass-style components, neon glow effects, and electric violet accents — futuristic and immersive.",
                category: "dark",
                accent: "#8b5cf6",
                tags: """["dark","violet","purple","futuristic"]""",
                themeData: """
{
  "colorTheme": "violet",
  "secondaryColorTheme": "fuchsia",
  "lightBackgroundTheme": "lavender",
  "darkBackgroundTheme": "purple-dark",
  "shadowIntensity": "strong",
  "gradientDirection": "to-br",
  "lightGradientTheme": "lavender-mist",
  "darkGradientTheme": "aurora",
  "customPrimaryColor": "",
  "customSecondaryColor": "",
  "customLightBgColor": "",
  "customDarkBgColor": "",
  "activePalette": "",
  "backgroundMode": "gradient",
  "gradientStartColor": "#1e1b4b",
  "gradientEndColor": "#581c87",
  "layoutTemplate": "nexus",
  "cardStyle": "glass",
  "animationLevel": "high",
  "fontSize": "medium",
  "showDetailPanel": true,
  "borderRadius": "large",
  "sidebarPosition": "left",
  "headerStyle": "transparent",
  "sidebarStyle": "floating",
  "buttonStyle": "rounded",
  "navigationStyle": "pills",
  "spacingSize": "comfortable",
  "iconStyle": "duotone",
  "inputStyle": "filled",
  "tableStyle": "glass",
  "badgeStyle": "glass",
  "avatarStyle": "default",
  "logoType": "sparkles",
  "logoAnimation": "fancy",
  "logoSize": "lg",
  "logoText": "MV",
  "showBreadcrumbs": true,
  "showUserAvatar": true,
  "showNotifications": false,
  "compactMode": false,
  "highContrast": false,
  "reducedMotion": false,
  "stickyHeader": true,
  "collapsibleSidebar": true,
  "showFooter": true,
  "autoSave": true,
  "showLogo": true,
  "formStyle": "glass",
  "loadingStyle": "quantum",
  "tooltipStyle": "glass",
  "modalStyle": "glass",
  "treeStyle": "glass",
  "datePickerStyle": "glass",
  "calendarStyle": "glass",
  "selectStyle": "glass",
  "switchStyle": "neon",
  "checkboxStyle": "neon",
  "radioStyle": "neon",
  "toastStyle": "glassmorphism",
  "showToastIcons": true,
  "toastDuration": 1200,
  "hoverEffectType": "glow",
  "hoverEffectIntensity": "strong"
}
"""
            ),
            ]
        );
    }
}
