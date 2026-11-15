using Identity.Domain.Entities;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Dashboard preset definitions for Compact Command and Neon Cyberpunk layouts.
/// </summary>
public static partial class DashboardPresetSeeder
{
    private static void AddCompactAndCyberpunkPresets(List<DashboardPreset> presets, ref int order, DateTime now)
    {
        presets.AddRange(
            [
            // ═══════════════════════════════════════════════════════════
            // #9 — Compact Data-Dense
            // ═══════════════════════════════════════════════════════════
            Create(
                ref order,
                now,
                name: "Compact Data-Dense",
                slug: "compact-data-dense",
                description: "Maximum information density with compact spacing, small fonts, and tight layouts for power users managing large datasets.",
                category: "productivity",
                accent: "#64748b",
                tags: """["compact","data","dense","power-user"]""",
                themeData: """
{
  "colorTheme": "zinc",
  "secondaryColorTheme": "slate",
  "lightBackgroundTheme": "neutral",
  "darkBackgroundTheme": "charcoal",
  "shadowIntensity": "none",
  "gradientDirection": "to-br",
  "lightGradientTheme": "none",
  "darkGradientTheme": "none",
  "customPrimaryColor": "",
  "customSecondaryColor": "",
  "customLightBgColor": "",
  "customDarkBgColor": "",
  "activePalette": "",
  "backgroundMode": "preset",
  "gradientStartColor": "",
  "gradientEndColor": "",
  "layoutTemplate": "nexus",
  "cardStyle": "default",
  "animationLevel": "none",
  "fontSize": "xs",
  "showDetailPanel": false,
  "borderRadius": "small",
  "sidebarPosition": "left",
  "headerStyle": "compact",
  "sidebarStyle": "compact",
  "buttonStyle": "sharp",
  "navigationStyle": "default",
  "spacingSize": "compact",
  "iconStyle": "minimal",
  "inputStyle": "default",
  "tableStyle": "bordered",
  "badgeStyle": "square",
  "avatarStyle": "square",
  "logoType": "image",
  "logoAnimation": "none",
  "logoSize": "sm",
  "logoText": "",
  "showBreadcrumbs": true,
  "showUserAvatar": false,
  "showNotifications": false,
  "compactMode": true,
  "highContrast": false,
  "reducedMotion": true,
  "stickyHeader": true,
  "collapsibleSidebar": true,
  "showFooter": false,
  "autoSave": true,
  "showLogo": false,
  "formStyle": "compact",
  "loadingStyle": "spinner",
  "tooltipStyle": "default",
  "modalStyle": "drawer",
  "treeStyle": "lines",
  "datePickerStyle": "default",
  "calendarStyle": "default",
  "selectStyle": "default",
  "switchStyle": "default",
  "checkboxStyle": "default",
  "radioStyle": "default",
  "toastStyle": "minimal",
  "showToastIcons": false,
  "toastDuration": 800,
  "hoverEffectType": "none",
  "hoverEffectIntensity": "none"
}
"""
            ),
            // ═══════════════════════════════════════════════════════════
            // #10 — Neon Cyberpunk
            // ═══════════════════════════════════════════════════════════
            Create(
                ref order,
                now,
                name: "Neon Cyberpunk",
                slug: "neon-cyberpunk",
                description: "Electric neon accents on deep black backgrounds with cyberpunk-styled components, matrix animations, and intense glow effects.",
                category: "creative",
                accent: "#22d3ee",
                tags: """["neon","cyberpunk","creative","futuristic"]""",
                themeData: """
{
  "colorTheme": "cyan",
  "secondaryColorTheme": "fuchsia",
  "lightBackgroundTheme": "default",
  "darkBackgroundTheme": "pitch",
  "shadowIntensity": "strong",
  "gradientDirection": "to-br",
  "lightGradientTheme": "none",
  "darkGradientTheme": "cyber-punk",
  "customPrimaryColor": "",
  "customSecondaryColor": "",
  "customLightBgColor": "",
  "customDarkBgColor": "",
  "activePalette": "",
  "backgroundMode": "gradient",
  "gradientStartColor": "#09090b",
  "gradientEndColor": "#1a1a2e",
  "layoutTemplate": "nexus",
  "cardStyle": "glass",
  "animationLevel": "high",
  "fontSize": "medium",
  "showDetailPanel": true,
  "borderRadius": "small",
  "sidebarPosition": "left",
  "headerStyle": "transparent",
  "sidebarStyle": "floating",
  "buttonStyle": "sharp",
  "navigationStyle": "pills",
  "spacingSize": "default",
  "iconStyle": "duotone",
  "inputStyle": "filled",
  "tableStyle": "cyberpunk",
  "badgeStyle": "glass",
  "avatarStyle": "hexagon",
  "logoType": "custom",
  "logoAnimation": "fancy",
  "logoSize": "lg",
  "logoText": "CYB",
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
  "formStyle": "neon",
  "loadingStyle": "matrix",
  "tooltipStyle": "neon",
  "modalStyle": "glass",
  "treeStyle": "neon",
  "datePickerStyle": "modern",
  "calendarStyle": "dark",
  "selectStyle": "cyberpunk",
  "switchStyle": "cyberpunk",
  "checkboxStyle": "cyberpunk",
  "radioStyle": "cyberpunk",
  "toastStyle": "neon",
  "showToastIcons": true,
  "toastDuration": 1500,
  "hoverEffectType": "glow",
  "hoverEffectIntensity": "strong"
}
"""
            ),
            ]
        );
    }
}
