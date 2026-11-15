using Identity.Domain.Entities;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Dashboard preset definitions for Arctic Minimal and Corporate Classic layouts.
/// </summary>
public static partial class DashboardPresetSeeder
{
    private static void AddMinimalAndCorporatePresets(List<DashboardPreset> presets, ref int order, DateTime now)
    {
        presets.AddRange(
            [
            // ═══════════════════════════════════════════════════════════
            // #3 — Minimal White
            // ═══════════════════════════════════════════════════════════
            Create(
                ref order,
                now,
                name: "Minimal White",
                slug: "minimal-white",
                description: "Ultra-clean whitespace design with thin borders, muted slate tones, and no animations — content takes center stage.",
                category: "minimal",
                accent: "#475569",
                tags: """["minimal","clean","white","zen"]""",
                themeData: """
{
  "colorTheme": "slate",
  "secondaryColorTheme": "zinc",
  "lightBackgroundTheme": "default",
  "darkBackgroundTheme": "default",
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
  "cardStyle": "bordered",
  "animationLevel": "none",
  "fontSize": "medium",
  "showDetailPanel": false,
  "borderRadius": "small",
  "sidebarPosition": "left",
  "headerStyle": "compact",
  "sidebarStyle": "minimal",
  "buttonStyle": "sharp",
  "navigationStyle": "underline",
  "spacingSize": "comfortable",
  "iconStyle": "outline",
  "inputStyle": "default",
  "tableStyle": "minimal",
  "badgeStyle": "minimal",
  "avatarStyle": "rounded",
  "logoType": "image",
  "logoAnimation": "none",
  "logoSize": "md",
  "logoText": "",
  "showBreadcrumbs": false,
  "showUserAvatar": true,
  "showNotifications": false,
  "compactMode": false,
  "highContrast": false,
  "reducedMotion": true,
  "stickyHeader": false,
  "collapsibleSidebar": true,
  "showFooter": false,
  "autoSave": true,
  "showLogo": true,
  "formStyle": "minimal",
  "loadingStyle": "dots",
  "tooltipStyle": "minimal",
  "modalStyle": "centered",
  "treeStyle": "minimal",
  "datePickerStyle": "minimal",
  "calendarStyle": "minimal",
  "selectStyle": "minimal",
  "switchStyle": "modern",
  "checkboxStyle": "minimal",
  "radioStyle": "minimal",
  "toastStyle": "minimal",
  "showToastIcons": false,
  "toastDuration": 800,
  "hoverEffectType": "none",
  "hoverEffectIntensity": "none"
}
"""
            ),
            // ═══════════════════════════════════════════════════════════
            // #4 — Corporate Blue
            // ═══════════════════════════════════════════════════════════
            Create(
                ref order,
                now,
                name: "Corporate Blue",
                slug: "corporate-blue",
                description: "Traditional enterprise blue with classic layout, bordered tables, and compact information density.",
                category: "corporate",
                accent: "#1d4ed8",
                tags: """["corporate","enterprise","blue","structured"]""",
                themeData: """
{
  "colorTheme": "blue",
  "secondaryColorTheme": "cyan",
  "lightBackgroundTheme": "cool",
  "darkBackgroundTheme": "slate",
  "shadowIntensity": "subtle",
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
  "cardStyle": "solid",
  "animationLevel": "minimal",
  "fontSize": "medium",
  "showDetailPanel": true,
  "borderRadius": "small",
  "sidebarPosition": "left",
  "headerStyle": "elevated",
  "sidebarStyle": "default",
  "buttonStyle": "small-round",
  "navigationStyle": "default",
  "spacingSize": "default",
  "iconStyle": "filled",
  "inputStyle": "default",
  "tableStyle": "bordered",
  "badgeStyle": "filled",
  "avatarStyle": "default",
  "logoType": "shield",
  "logoAnimation": "none",
  "logoSize": "lg",
  "logoText": "CB",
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
  "formStyle": "default",
  "loadingStyle": "spinner",
  "tooltipStyle": "default",
  "modalStyle": "default",
  "treeStyle": "professional",
  "datePickerStyle": "default",
  "calendarStyle": "default",
  "selectStyle": "professional",
  "switchStyle": "default",
  "checkboxStyle": "default",
  "radioStyle": "default",
  "toastStyle": "classic",
  "showToastIcons": true,
  "toastDuration": 1000,
  "hoverEffectType": "elevate",
  "hoverEffectIntensity": "small"
}
"""
            ),
            ]
        );
    }
}
