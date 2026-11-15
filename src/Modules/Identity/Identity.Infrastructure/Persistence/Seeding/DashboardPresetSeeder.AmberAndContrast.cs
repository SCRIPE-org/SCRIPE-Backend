using Identity.Domain.Entities;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Dashboard preset definitions for Amber Energy and High Contrast layouts.
/// </summary>
public static partial class DashboardPresetSeeder
{
    private static void AddAmberAndContrastPresets(List<DashboardPreset> presets, ref int order, DateTime now)
    {
        presets.AddRange(
            [
            // ═══════════════════════════════════════════════════════════
            // #7 — Warm Amber
            // ═══════════════════════════════════════════════════════════
            Create(
                ref order,
                now,
                name: "Warm Amber",
                slug: "warm-amber",
                description: "Organic amber-and-cream tones with warm backgrounds, elegant components, and earthy styling — cozy and inviting.",
                category: "nature",
                accent: "#b45309",
                tags: """["warm","amber","organic","earthy"]""",
                themeData: """
{
  "colorTheme": "amber",
  "secondaryColorTheme": "orange",
  "lightBackgroundTheme": "cream",
  "darkBackgroundTheme": "warm-dark",
  "shadowIntensity": "moderate",
  "gradientDirection": "to-br",
  "lightGradientTheme": "golden-hour",
  "darkGradientTheme": "ember",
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
  "borderRadius": "default",
  "sidebarPosition": "left",
  "headerStyle": "default",
  "sidebarStyle": "default",
  "buttonStyle": "default",
  "navigationStyle": "underline",
  "spacingSize": "comfortable",
  "iconStyle": "outline",
  "inputStyle": "default",
  "tableStyle": "default",
  "badgeStyle": "default",
  "avatarStyle": "rounded",
  "logoType": "image",
  "logoAnimation": "none",
  "logoSize": "lg",
  "logoText": "WA",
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
  "loadingStyle": "pulse",
  "tooltipStyle": "elegant",
  "modalStyle": "centered",
  "treeStyle": "elegant",
  "datePickerStyle": "elegant",
  "calendarStyle": "elegant",
  "selectStyle": "elegant",
  "switchStyle": "default",
  "checkboxStyle": "elegant",
  "radioStyle": "elegant",
  "toastStyle": "classic",
  "showToastIcons": true,
  "toastDuration": 1000,
  "hoverEffectType": "elevate",
  "hoverEffectIntensity": "small"
}
"""
            ),
            // ═══════════════════════════════════════════════════════════
            // #8 — High Contrast (WCAG/A11y)
            // ═══════════════════════════════════════════════════════════
            Create(
                ref order,
                now,
                name: "High Contrast",
                slug: "high-contrast",
                description: "Accessibility-first design with maximum contrast ratios, no animations, sharp borders, and clear focus indicators — WCAG AAA optimized.",
                category: "accessible",
                accent: "#000000",
                tags: """["accessible","high-contrast","wcag","a11y"]""",
                themeData: """
{
  "colorTheme": "slate",
  "secondaryColorTheme": "zinc",
  "lightBackgroundTheme": "default",
  "darkBackgroundTheme": "pitch",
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
  "fontSize": "large",
  "showDetailPanel": true,
  "borderRadius": "none",
  "sidebarPosition": "left",
  "headerStyle": "default",
  "sidebarStyle": "default",
  "buttonStyle": "sharp",
  "navigationStyle": "default",
  "spacingSize": "spacious",
  "iconStyle": "filled",
  "inputStyle": "default",
  "tableStyle": "bordered",
  "badgeStyle": "filled",
  "avatarStyle": "square",
  "logoType": "image",
  "logoAnimation": "none",
  "logoSize": "lg",
  "logoText": "",
  "showBreadcrumbs": true,
  "showUserAvatar": true,
  "showNotifications": false,
  "compactMode": false,
  "highContrast": true,
  "reducedMotion": true,
  "stickyHeader": true,
  "collapsibleSidebar": true,
  "showFooter": true,
  "autoSave": true,
  "showLogo": true,
  "formStyle": "spacious",
  "loadingStyle": "spinner",
  "tooltipStyle": "default",
  "modalStyle": "default",
  "treeStyle": "lines",
  "datePickerStyle": "default",
  "calendarStyle": "default",
  "selectStyle": "default",
  "switchStyle": "default",
  "checkboxStyle": "default",
  "radioStyle": "default",
  "toastStyle": "classic",
  "showToastIcons": true,
  "toastDuration": 2000,
  "hoverEffectType": "none",
  "hoverEffectIntensity": "none"
}
"""
            ),
            ]
        );
    }
}
