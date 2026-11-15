using Identity.Domain.Entities;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Dashboard preset definitions for Sunset Gold and Rose Quartz layouts.
/// </summary>
public static partial class DashboardPresetSeeder
{
    private static void AddGoldAndRosePresets(List<DashboardPreset> presets, ref int order, DateTime now)
    {
        presets.AddRange(
            [
            // ═══════════════════════════════════════════════════════════
            // #11 — Executive Gold
            // ═══════════════════════════════════════════════════════════
            Create(
                ref order,
                now,
                name: "Executive Gold",
                slug: "executive-gold",
                description: "Premium gold-and-navy luxury theme with executive layout, elegant serif-inspired components, and refined animations.",
                category: "luxury",
                accent: "#d97706",
                tags: """["luxury","gold","executive","premium"]""",
                themeData: """
{
  "colorTheme": "gold",
  "secondaryColorTheme": "amber",
  "lightBackgroundTheme": "cream",
  "darkBackgroundTheme": "navy",
  "shadowIntensity": "moderate",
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
  "cardStyle": "elevated",
  "animationLevel": "minimal",
  "fontSize": "medium",
  "showDetailPanel": true,
  "borderRadius": "small",
  "sidebarPosition": "left",
  "headerStyle": "elevated",
  "sidebarStyle": "default",
  "buttonStyle": "small-round",
  "navigationStyle": "underline",
  "spacingSize": "comfortable",
  "iconStyle": "filled",
  "inputStyle": "default",
  "tableStyle": "luxury",
  "badgeStyle": "filled",
  "avatarStyle": "default",
  "logoType": "shield",
  "logoAnimation": "none",
  "logoSize": "lg",
  "logoText": "EX",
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
  "formStyle": "elegant",
  "loadingStyle": "spinner",
  "tooltipStyle": "elegant",
  "modalStyle": "centered",
  "treeStyle": "elegant",
  "datePickerStyle": "elegant",
  "calendarStyle": "elegant",
  "selectStyle": "luxury",
  "switchStyle": "modern",
  "checkboxStyle": "luxury",
  "radioStyle": "luxury",
  "toastStyle": "classic",
  "showToastIcons": true,
  "toastDuration": 1000,
  "hoverEffectType": "elevate",
  "hoverEffectIntensity": "medium"
}
"""
            ),
            // ═══════════════════════════════════════════════════════════
            // #12 — Rose Elegant
            // ═══════════════════════════════════════════════════════════
            Create(
                ref order,
                now,
                name: "Rose Elegant",
                slug: "rose-elegant",
                description: "Delicate rose-pink tones with rose backgrounds, organic form elements, and soft animations — refined and welcoming.",
                category: "elegant",
                accent: "#f43f5e",
                tags: """["rose","elegant","pink","feminine"]""",
                themeData: """
{
  "colorTheme": "rose",
  "secondaryColorTheme": "pink",
  "lightBackgroundTheme": "rose",
  "darkBackgroundTheme": "crimson",
  "shadowIntensity": "subtle",
  "gradientDirection": "to-br",
  "lightGradientTheme": "blush",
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
  "animationLevel": "moderate",
  "fontSize": "medium",
  "showDetailPanel": true,
  "borderRadius": "large",
  "sidebarPosition": "left",
  "headerStyle": "default",
  "sidebarStyle": "default",
  "buttonStyle": "large-round",
  "navigationStyle": "pills",
  "spacingSize": "comfortable",
  "iconStyle": "outline",
  "inputStyle": "rounded",
  "tableStyle": "default",
  "badgeStyle": "pill",
  "avatarStyle": "default",
  "logoType": "sparkles",
  "logoAnimation": "pulse",
  "logoSize": "lg",
  "logoText": "RE",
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
  "formStyle": "elegant",
  "loadingStyle": "wave",
  "tooltipStyle": "bubble",
  "modalStyle": "centered",
  "treeStyle": "organic",
  "datePickerStyle": "elegant",
  "calendarStyle": "elegant",
  "selectStyle": "elegant",
  "switchStyle": "ios",
  "checkboxStyle": "elegant",
  "radioStyle": "elegant",
  "toastStyle": "modern",
  "showToastIcons": true,
  "toastDuration": 1000,
  "hoverEffectType": "scale",
  "hoverEffectIntensity": "small"
}
"""
            ),
            ]
        );
    }
}
