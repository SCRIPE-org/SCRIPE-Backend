using System.Globalization;
using System.Text;
using Core.Application.Documents;

namespace Core.Infrastructure.Documents;

/// <summary>
/// WCAG 2.1 contrast-safety and color utilities for Nexus and tenant-branded document rendering.
/// Guarantees >= 4.5:1 readable ink/surface combinations and safe monogram generation.
/// </summary>
public static class DocumentColorHelper
{
    public static string NormalizeHex(string? hex, string fallbackHex)
    {
        if (TryParseHexRgb(hex, out var r, out var g, out var b))
        {
            return $"#{r:X2}{g:X2}{b:X2}";
        }

        return fallbackHex;
    }

    public static bool TryParseHexRgb(string? hex, out byte r, out byte g, out byte b)
    {
        r = 0;
        g = 0;
        b = 0;
        if (string.IsNullOrWhiteSpace(hex))
        {
            return false;
        }

        var span = hex.AsSpan().Trim();
        if (span.StartsWith("#"))
        {
            span = span[1..];
        }

        if (span.Length == 3)
        {
            if (
                !byte.TryParse(
                    [span[0], span[0]],
                    NumberStyles.HexNumber,
                    CultureInfo.InvariantCulture,
                    out r
                )
                || !byte.TryParse(
                    [span[1], span[1]],
                    NumberStyles.HexNumber,
                    CultureInfo.InvariantCulture,
                    out g
                )
                || !byte.TryParse(
                    [span[2], span[2]],
                    NumberStyles.HexNumber,
                    CultureInfo.InvariantCulture,
                    out b
                )
            )
            {
                return false;
            }

            return true;
        }

        if (span.Length != 6)
        {
            return false;
        }

        return byte.TryParse(span[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out r)
            && byte.TryParse(
                span[2..4],
                NumberStyles.HexNumber,
                CultureInfo.InvariantCulture,
                out g
            )
            && byte.TryParse(
                span[4..6],
                NumberStyles.HexNumber,
                CultureInfo.InvariantCulture,
                out b
            );
    }

    public static double GetContrastRatio(string hexA, string hexB)
    {
        if (
            !TryParseHexRgb(hexA, out var r1, out var g1, out var b1)
            || !TryParseHexRgb(hexB, out var r2, out var g2, out var b2)
        )
        {
            return 1.0;
        }

        var l1 = GetRelativeLuminance(r1, g1, b1);
        var l2 = GetRelativeLuminance(r2, g2, b2);
        var lighter = Math.Max(l1, l2);
        var darker = Math.Min(l1, l2);
        return (lighter + 0.05) / (darker + 0.05);
    }

    public static string PickAccessibleInk(string backgroundHex)
    {
        var darkRatio = GetContrastRatio(backgroundHex, NexusDocumentPalette.VoidHex);
        var whiteRatio = GetContrastRatio(backgroundHex, NexusDocumentPalette.SurfaceWhiteHex);
        return darkRatio >= whiteRatio
            ? NexusDocumentPalette.VoidHex
            : NexusDocumentPalette.SurfaceWhiteHex;
    }

    public static string EnsureReadableOnLight(
        string? candidateHex,
        string lightSurfaceHex = NexusDocumentPalette.LightGroundHex,
        string fallbackHex = NexusDocumentPalette.LightAccentTextHex
    )
    {
        var normalized = NormalizeHex(candidateHex, fallbackHex);
        if (
            GetContrastRatio(normalized, lightSurfaceHex) >= 4.5
            && GetContrastRatio(normalized, NexusDocumentPalette.SurfaceWhiteHex) >= 4.5
        )
        {
            return normalized;
        }

        if (!TryParseHexRgb(normalized, out var r, out var g, out var b))
        {
            return fallbackHex;
        }

        // Iteratively darken towards ink while preserving hue until >= 4.5:1 on both white & light ground.
        for (var step = 1; step <= 16; step++)
        {
            var factor = 1.0 - (step * 0.055);
            if (factor <= 0.1)
            {
                break;
            }

            var dr = (byte)Math.Clamp((int)Math.Round(r * factor), 0, 255);
            var dg = (byte)Math.Clamp((int)Math.Round(g * factor), 0, 255);
            var db = (byte)Math.Clamp((int)Math.Round(b * factor), 0, 255);
            var candidate = $"#{dr:X2}{dg:X2}{db:X2}";
            if (
                GetContrastRatio(candidate, lightSurfaceHex) >= 4.5
                && GetContrastRatio(candidate, NexusDocumentPalette.SurfaceWhiteHex) >= 4.5
            )
            {
                return candidate;
            }
        }

        return fallbackHex;
    }

    public static string EnsureReadableOnDark(
        string? candidateHex,
        string darkSurfaceHex = NexusDocumentPalette.VoidHex,
        string fallbackHex = NexusDocumentPalette.SignalLimeHex
    )
    {
        var normalized = NormalizeHex(candidateHex, fallbackHex);
        return GetContrastRatio(normalized, darkSurfaceHex) >= 4.5 ? normalized : fallbackHex;
    }

    public static string BuildMonogram(string? displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName))
        {
            return "OR";
        }

        var parts = displayName
            .Trim()
            .Split([' ', '-', '_', '.'], StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length >= 2)
        {
            var sb = new StringBuilder(2);
            sb.Append(char.ToUpperInvariant(parts[0][0]));
            sb.Append(char.ToUpperInvariant(parts[1][0]));
            return sb.ToString();
        }

        var single = parts[0];
        return single.Length >= 2
            ? string.Concat(char.ToUpperInvariant(single[0]), char.ToUpperInvariant(single[1]))
            : char.ToUpperInvariant(single[0]).ToString();
    }

    private static double GetRelativeLuminance(byte r, byte g, byte b)
    {
        static double Linearize(byte channel)
        {
            var srgb = channel / 255.0;
            return srgb <= 0.03928 ? srgb / 12.92 : Math.Pow((srgb + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Linearize(r)) + (0.7152 * Linearize(g)) + (0.0722 * Linearize(b));
    }
}
