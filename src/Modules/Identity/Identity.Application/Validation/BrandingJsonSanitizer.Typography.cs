namespace Identity.Application.Validation;

/// <summary>
/// URL key classification, typography, and safe-value validation helpers for <see cref="BrandingJsonSanitizer"/>.
/// </summary>
public static partial class BrandingJsonSanitizer
{
    private static readonly HashSet<string> UrlKeyNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "url",
        "href",
        "src",
        "logo",
        "logoUrl",
        "darkLogoUrl",
        "lightLogoUrl",
        "favicon",
        "faviconUrl",
        "backgroundImage",
        "backgroundImageUrl",
        "heroImage",
        "heroImageUrl",
        "bannerImage",
        "bannerUrl",
        "termsOfServiceUrl",
        "privacyPolicyUrl",
        "supportUrl",
        "redirectUrl",
        "avatar",
        "avatarUrl",
        "avatarUrls",
        "thumbnail",
        "thumbnailUrl",
        "poster",
        "posterUrl",
        "companyLogo",
        "image",
        "iconUrl",
    };

    private static readonly string[] StyleTokenPrefixes =
    [
        "color.",
        "dark.color.",
        "dark.bg.",
        "dark.overlay.",
        "panel.",
        "bg.",
        "text.",
        "radius.",
        "shadow.",
        "overlay.",
        "spacing.",
        "font.",
    ];

    private static readonly HashSet<string> FontFamilyKeyNames = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "font.heading",
        "font.body",
        "font.bodyAr",
        "fontFamily",
        "fontFamilyAr",
        "headingFont",
        "bodyFont",
    };

    /// <summary>
    /// Governed local/bundled font allowlist aligned with Studio Typography options,
    /// DemoBundles, and LoginThemeSeeder records (blocks arbitrary external fonts / CSS injection).
    /// </summary>
    private static readonly HashSet<string> AllowedFontFamilies = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        // Generic CSS font keywords
        "system-ui",
        "sans-serif",
        "serif",
        "monospace",
        "inherit",
        "initial",
        // English Studio & Marketplace governed fonts
        "Inter",
        "Roboto",
        "Poppins",
        "Outfit",
        "Plus Jakarta Sans",
        "DM Sans",
        "Source Sans 3",
        "Source Sans Pro",
        "Source Serif Pro",
        "Nunito",
        "Lato",
        "Montserrat",
        "Open Sans",
        "Raleway",
        "Work Sans",
        "Manrope",
        "Geist",
        "Figtree",
        "Lexend",
        "Sora",
        "Bricolage Grotesque",
        "Barlow Condensed",
        "Bitter",
        "Bodoni Moda",
        "Cinzel",
        "Comfortaa",
        "Cormorant Garamond",
        "Crimson Pro",
        "EB Garamond",
        "Fira Code",
        "IBM Plex Sans",
        "JetBrains Mono",
        "Josefin Sans",
        "Libre Baskerville",
        "Merriweather",
        "Newsreader",
        "Noto Sans",
        "Playfair Display",
        "Quicksand",
        "Space Grotesk",
        "Space Mono",
        "Spectral",
        "Urbanist",
        "Varela Round",
        "VT323",
        // Arabic Studio & Marketplace governed fonts
        "Cairo",
        "Tajawal",
        "IBM Plex Sans Arabic",
        "Noto Kufi Arabic",
        "Noto Sans Arabic",
        "Amiri",
        "Aref Ruqaa",
        "El Messiri",
        "Almarai",
        "Changa",
        "Readex Pro",
        "Rubik",
        "Scheherazade New",
    };

    private static bool IsTokenContainerKey(string key) =>
        key.Equals("tokens", StringComparison.OrdinalIgnoreCase)
        || key.Equals("colors", StringComparison.OrdinalIgnoreCase)
        || key.Equals("designTokens", StringComparison.OrdinalIgnoreCase)
        || key.Equals("themeTokens", StringComparison.OrdinalIgnoreCase);

    private static bool IsUrlKey(string key) =>
        UrlKeyNames.Contains(key)
        || key.EndsWith("Url", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("Urls", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("Href", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("Src", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("Image", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("Images", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("Logo", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("Logos", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("Favicon", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("Avatar", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("Avatars", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("Thumbnail", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("Poster", StringComparison.OrdinalIgnoreCase);

    private static bool IsColorOrStyleTokenKey(string key) =>
        StyleTokenPrefixes.Any(p => key.StartsWith(p, StringComparison.OrdinalIgnoreCase))
        || key.EndsWith("Color", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("Colors", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("Bg", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("Font", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("FontFamily", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("Radius", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("Shadow", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("Gradient", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("Opacity", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("Blur", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("Spacing", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("Padding", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("LetterSpacing", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("LineHeight", StringComparison.OrdinalIgnoreCase);

    private static bool IsFontFamilyKey(string key) =>
        FontFamilyKeyNames.Contains(key)
        || key.EndsWith(".fontFamily", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith(".fontFamilyAr", StringComparison.OrdinalIgnoreCase);

    private static bool IsValidFontFamilyValue(string value)
    {
        if (value.IndexOfAny([';', '{', '}', '<', '>', ':', '?', '&', '=', '\\']) >= 0)
        {
            return false;
        }

        var parts = value.Split(',', StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
        {
            return false;
        }

        foreach (var rawPart in parts)
        {
            if (string.IsNullOrWhiteSpace(rawPart))
            {
                return false;
            }

            var candidate = rawPart;
            if (
                candidate.Length >= 2
                && (
                    (candidate.StartsWith('\'') && candidate.EndsWith('\''))
                    || (candidate.StartsWith('"') && candidate.EndsWith('"'))
                )
            )
            {
                candidate = candidate[1..^1].Trim();
            }

            if (
                string.IsNullOrWhiteSpace(candidate)
                || candidate.IndexOfAny(['\'', '"']) >= 0
                || !AllowedFontFamilies.Contains(candidate)
            )
            {
                return false;
            }
        }

        return true;
    }
}
