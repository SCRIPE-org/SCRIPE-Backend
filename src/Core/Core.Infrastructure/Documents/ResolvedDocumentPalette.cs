using Core.Application.Documents;
using SkiaSharp;

namespace Core.Infrastructure.Documents;

/// <summary>
/// WCAG-verified color tokens and branding flags resolved from a <see cref="DocumentBrandContext"/>.
/// Guarantees zero SCRIPE marks in <see cref="DocumentBrandingMode.TenantWhiteLabel"/> mode and safe
/// monogram fallback when tenant logo bytes are absent or invalid.
/// </summary>
public sealed record ResolvedDocumentPalette(
    DocumentBrandingMode Mode,
    string PrimaryHex,
    string PrimaryInkHex,
    string AccentHex,
    string AccentInkHex,
    string LightAccentTextHex,
    string DisplayName,
    string Monogram,
    byte[]? ValidatedLogoBytes,
    bool ShowScripeMark,
    bool IsRtl,
    string? FooterText
)
{
    public static ResolvedDocumentPalette Resolve(DocumentBrandContext brand)
    {
        ArgumentNullException.ThrowIfNull(brand);

        var primaryHex =
            brand.Mode == DocumentBrandingMode.ScripeDefault
                ? NexusDocumentPalette.VoidHex
                : DocumentColorHelper.NormalizeHex(brand.PrimaryHex, NexusDocumentPalette.VoidHex);
        var primaryInkHex = DocumentColorHelper.PickAccessibleInk(primaryHex);

        var accentHex =
            brand.Mode == DocumentBrandingMode.ScripeDefault
                ? NexusDocumentPalette.SignalLimeHex
                : DocumentColorHelper.NormalizeHex(
                    brand.AccentHex,
                    NexusDocumentPalette.SignalLimeHex
                );
        var accentInkHex = DocumentColorHelper.PickAccessibleInk(accentHex);

        var lightAccentTextHex = DocumentColorHelper.EnsureReadableOnLight(
            brand.Mode == DocumentBrandingMode.ScripeDefault
                ? NexusDocumentPalette.LightAccentTextHex
                : brand.LightAccentTextHex,
            NexusDocumentPalette.LightGroundHex,
            NexusDocumentPalette.LightAccentTextHex
        );

        var rawDisplayName = !string.IsNullOrWhiteSpace(brand.CompanyDisplayName)
            ? brand.CompanyDisplayName.Trim()
            : brand.TenantName?.Trim() ?? string.Empty;

        var displayName =
            brand.Mode == DocumentBrandingMode.TenantWhiteLabel
                ? (
                    string.IsNullOrWhiteSpace(rawDisplayName)
                    || rawDisplayName.Equals("SCRIPE", StringComparison.OrdinalIgnoreCase)
                        ? "Organization"
                        : rawDisplayName
                )
                : (string.IsNullOrWhiteSpace(rawDisplayName) ? "SCRIPE" : rawDisplayName);

        var showScripeMark = brand.Mode switch
        {
            DocumentBrandingMode.TenantWhiteLabel => false,
            DocumentBrandingMode.ScripeDefault => true,
            _ => brand.ShowScripeFooterMark,
        };

        var sanitizedFooter =
            brand.Mode == DocumentBrandingMode.TenantWhiteLabel
                ? StripScripeBrandMentions(brand.FooterText)
                : brand.FooterText;

        var validLogo = ValidateRasterLogo(brand.LogoBytes);

        return new ResolvedDocumentPalette(
            Mode: brand.Mode,
            PrimaryHex: primaryHex,
            PrimaryInkHex: primaryInkHex,
            AccentHex: accentHex,
            AccentInkHex: accentInkHex,
            LightAccentTextHex: lightAccentTextHex,
            DisplayName: displayName,
            Monogram: DocumentColorHelper.BuildMonogram(displayName),
            ValidatedLogoBytes: validLogo,
            ShowScripeMark: showScripeMark,
            IsRtl: brand.IsRtl,
            FooterText: sanitizedFooter
        );
    }

    private static string? StripScripeBrandMentions(string? footer)
    {
        if (string.IsNullOrWhiteSpace(footer))
        {
            return null;
        }

        return footer.Contains("SCRIPE", StringComparison.OrdinalIgnoreCase) ? null : footer.Trim();
    }

    private static byte[]? ValidateRasterLogo(byte[]? bytes)
    {
        if (bytes is null || bytes.Length < 12)
        {
            return null;
        }

        try
        {
            using var skData = SKData.CreateCopy(bytes);
            using var image = SKImage.FromEncodedData(skData);
            if (image is null || image.Width <= 0 || image.Height <= 0)
            {
                return null;
            }

            // Re-encode WebP or exotic formats to PNG so QuestPDF always embeds a clean PNG/JPEG raster.
            var isPng =
                bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47;
            var isJpeg = bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF;
            if (isPng || isJpeg)
            {
                return bytes;
            }

            using var encoded = image.Encode(SKEncodedImageFormat.Png, 95);
            return encoded.ToArray();
        }
        catch
        {
            return null;
        }
    }
}
