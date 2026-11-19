using Identity.Domain.Entities;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Dashboard preset definitions for Command Center Default and Midnight OLED Dark layouts.
/// </summary>
public static partial class DashboardPresetSeeder
{
    private static void AddDefaultAndDarkPresets(
        List<DashboardPreset> presets,
        ref int order,
        DateTime now
    )
    {
        presets.AddRange([
            // ═══════════════════════════════════════════════════════════
            // #1 — SCRIPE Default
            //
            // This preset MUST mirror `defaultSettings` in
            // SCRIPE-Frontend/src/core/settings/defaults.ts. The product
            // decision is ONE SHELL — nexus — so every built-in preset below
            // now sets "layoutTemplate": "nexus". The old per-preset layouts
            // (modern / minimal / classic / navigation / elegant / compact /
            // hud / executive) were deleted along with their layout code;
            // dashboard-layout falls back to NexusLayout for any unknown stored
            // value, so pre-existing rows still render.
            //
            // NOTE: this seeder is seed-once (it no-ops when the table is
            // non-empty), so an existing database keeps the old row. Reseed to
            // pick this up.
            // ═══════════════════════════════════════════════════════════
            Create(
                ref order,
                now,
                name: "SCRIPE Default",
                slug: "scripe-default",
                description: "The official SCRIPE default — the nexus workspace shell with the standard platform colours.",
                category: "minimal",
                accent: "#7c3aed",
                tags: """["default","workspace","professional"]""",
                themeData: """
{
  "colorTheme": "blue",
  "secondaryColorTheme": "indigo",
  "lightBackgroundTheme": "default",
  "darkBackgroundTheme": "slate",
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
  "cardStyle": "default",
  "animationLevel": "moderate",
  "fontSize": "medium",
  "showDetailPanel": true,
  "borderRadius": "default",
  "sidebarPosition": "left",
  "headerStyle": "default",
  "sidebarStyle": "default",
  "buttonStyle": "default",
  "navigationStyle": "default",
  "spacingSize": "default",
  "iconStyle": "outline",
  "inputStyle": "default",
  "tableStyle": "default",
  "badgeStyle": "default",
  "avatarStyle": "default",
  "logoType": "image",
  "logoAnimation": "none",
  "logoSize": "xl",
  "logoText": "SA",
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
  "treeStyle": "modern",
  "datePickerStyle": "modern",
  "calendarStyle": "modern",
  "selectStyle": "default",
  "switchStyle": "modern",
  "checkboxStyle": "default",
  "radioStyle": "default",
  "toastStyle": "classic",
  "showToastIcons": true,
  "toastDuration": 1000,
  "hoverEffectType": "elevate",
  "hoverEffectIntensity": "none"
}
"""
            ),
            // ═══════════════════════════════════════════════════════════
            // #2 — Dark Professional
            // ═══════════════════════════════════════════════════════════
            Create(
                ref order,
                now,
                name: "Dark Professional",
                slug: "dark-professional",
                description: "Sleek dark-first theme with indigo accents, filled inputs, and minimal table styling — easy on the eyes for all-day use.",
                category: "dark",
                accent: "#6366f1",
                tags: """["dark","professional","indigo","modern"]""",
                themeData: """
{
  "colorTheme": "indigo",
  "secondaryColorTheme": "violet",
  "lightBackgroundTheme": "default",
  "darkBackgroundTheme": "slate",
  "shadowIntensity": "subtle",
  "gradientDirection": "to-br",
  "lightGradientTheme": "none",
  "darkGradientTheme": "midnight-blue",
  "customPrimaryColor": "",
  "customSecondaryColor": "",
  "customLightBgColor": "",
  "customDarkBgColor": "",
  "activePalette": "",
  "backgroundMode": "preset",
  "gradientStartColor": "",
  "gradientEndColor": "",
  "layoutTemplate": "nexus",
  "cardStyle": "glass",
  "animationLevel": "moderate",
  "fontSize": "medium",
  "showDetailPanel": true,
  "borderRadius": "default",
  "sidebarPosition": "left",
  "headerStyle": "compact",
  "sidebarStyle": "default",
  "buttonStyle": "medium-round",
  "navigationStyle": "pills",
  "spacingSize": "default",
  "iconStyle": "filled",
  "inputStyle": "filled",
  "tableStyle": "minimal",
  "badgeStyle": "modern",
  "avatarStyle": "default",
  "logoType": "sparkles",
  "logoAnimation": "pulse",
  "logoSize": "lg",
  "logoText": "NX",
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
  "formStyle": "modern",
  "loadingStyle": "orbit",
  "tooltipStyle": "glass",
  "modalStyle": "glass",
  "treeStyle": "glass",
  "datePickerStyle": "modern",
  "calendarStyle": "modern",
  "selectStyle": "modern",
  "switchStyle": "modern",
  "checkboxStyle": "modern",
  "radioStyle": "modern",
  "toastStyle": "modern",
  "showToastIcons": true,
  "toastDuration": 1000,
  "hoverEffectType": "glow",
  "hoverEffectIntensity": "small"
}
"""
            ),
        ]);
    }
}
