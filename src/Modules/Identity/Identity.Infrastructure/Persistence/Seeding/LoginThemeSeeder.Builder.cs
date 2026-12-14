using Identity.Domain.Entities;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Entity builder and schema v1 JSON serializer helpers for login marketplace themes.
/// </summary>
public static partial class LoginThemeSeeder
{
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
        var customCssProperty = string.IsNullOrWhiteSpace(css)
            ? string.Empty
            : $"\"customCss\": \"{css}\",\n                ";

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
                {{customCssProperty}}"colors": {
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
