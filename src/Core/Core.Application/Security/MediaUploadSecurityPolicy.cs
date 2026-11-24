using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Core.Application.Security;

/// <summary>
/// Canonical media upload security guards shared across single-shot <c>FileService</c>
/// and chunked <c>UploadChunkCommandHandler</c>: strict SVG XML/XSS sanitization (including
/// inline <c>style</c> attribute stripping) and file magic-byte verification (including
/// container video signatures <c>.mp4</c>, <c>.mov</c>, <c>.avi</c>).
/// </summary>
public static class MediaUploadSecurityPolicy
{
    private static readonly HashSet<string> DangerousSvgElements = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "script",
        "foreignObject",
        "iframe",
        "embed",
        "object",
        "applet",
        "meta",
        "link",
        "base",
        "set",
        "animate",
        "animateMotion",
        "animateTransform",
        "use",
        "style",
        "handler",
        "listener",
    };

    private static readonly Dictionary<string, byte[][]> PrefixMagicBytes = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        ["jpg"] = [new byte[] { 0xFF, 0xD8, 0xFF }],
        ["jpeg"] = [new byte[] { 0xFF, 0xD8, 0xFF }],
        ["png"] = [new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }],
        ["gif"] =
        [
            new byte[] { 0x47, 0x49, 0x46, 0x38, 0x37, 0x61 },
            new byte[] { 0x47, 0x49, 0x46, 0x38, 0x39, 0x61 },
        ],
        ["pdf"] = [new byte[] { 0x25, 0x50, 0x44, 0x46 }],
        ["webp"] = [new byte[] { 0x52, 0x49, 0x46, 0x46 }],
        ["ico"] = [new byte[] { 0x00, 0x00, 0x01, 0x00 }],
        ["webm"] = [new byte[] { 0x1A, 0x45, 0xDF, 0xA3 }],
        ["ogg"] = [new byte[] { 0x4F, 0x67, 0x67, 0x53 }],
        ["docx"] = [new byte[] { 0x50, 0x4B, 0x03, 0x04 }],
        ["xlsx"] = [new byte[] { 0x50, 0x4B, 0x03, 0x04 }],
        ["pptx"] = [new byte[] { 0x50, 0x4B, 0x03, 0x04 }],
        ["doc"] = [new byte[] { 0xD0, 0xCF, 0x11, 0xE0 }],
        ["xls"] = [new byte[] { 0xD0, 0xCF, 0x11, 0xE0 }],
    };

    private static readonly byte[] IsoBaseMediaFtyp = "ftyp"u8.ToArray();
    private static readonly byte[] RiffHeader = "RIFF"u8.ToArray();
    private static readonly byte[] AviMarker = "AVI "u8.ToArray();
    private static readonly byte[][] QuickTimeAtoms =
    [
        "ftyp"u8.ToArray(),
        "moov"u8.ToArray(),
        "mdat"u8.ToArray(),
        "wide"u8.ToArray(),
        "free"u8.ToArray(),
        "pnot"u8.ToArray(),
    ];

    /// <summary>
    /// Strips dangerous SVG elements, SMIL animation hooks, event-handler attributes,
    /// obfuscated dangerous URI schemes, and inline <c>style</c> attributes while prohibiting DTD/XXE.
    /// </summary>
    public static string SanitizeSvgContent(string svgContent)
    {
        var readerSettings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
        };
        using var xmlReader = XmlReader.Create(new StringReader(svgContent), readerSettings);
        var doc = XDocument.Load(xmlReader);

        doc.Descendants().Where(e => DangerousSvgElements.Contains(e.Name.LocalName)).Remove();

        foreach (var el in doc.Descendants())
        {
            var dangerousAttrs = el.Attributes().Where(IsDangerousSvgAttribute).ToList();
            foreach (var attr in dangerousAttrs)
                attr.Remove();
        }

        return doc.ToString();
    }

    private static bool IsDangerousSvgAttribute(XAttribute attr)
    {
        var localName = attr.Name.LocalName;
        if (
            localName.StartsWith("on", StringComparison.OrdinalIgnoreCase)
            || string.Equals(localName, "style", StringComparison.OrdinalIgnoreCase)
        )
        {
            return true;
        }

        var normalized = new string(
            attr.Value.Where(c => !char.IsWhiteSpace(c) && !char.IsControl(c)).ToArray()
        );

        if (
            normalized.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase)
            || normalized.StartsWith("vbscript:", StringComparison.OrdinalIgnoreCase)
            || normalized.StartsWith("data:", StringComparison.OrdinalIgnoreCase)
        )
        {
            return true;
        }

        return string.Equals(localName, "attributeName", StringComparison.OrdinalIgnoreCase)
            && (
                normalized.StartsWith("on", StringComparison.OrdinalIgnoreCase)
                || normalized.Contains("href", StringComparison.OrdinalIgnoreCase)
                || string.Equals(normalized, "src", StringComparison.OrdinalIgnoreCase)
                || string.Equals(normalized, "style", StringComparison.OrdinalIgnoreCase)
            );
    }

    /// <summary>
    /// Validates that <paramref name="stream"/> carries expected magic-byte signatures for
    /// <paramref name="extension"/>, including container headers for <c>.mp4</c>, <c>.mov</c>, and <c>.avi</c>.
    /// Rewinds seekable streams back to their original position.
    /// </summary>
    public static bool ValidateMagicBytes(Stream stream, string extension)
    {
        var normalizedExt = extension.Trim().TrimStart('.');
        var originalPos = stream.CanSeek ? stream.Position : 0;

        try
        {
            if (string.Equals(normalizedExt, "mp4", StringComparison.OrdinalIgnoreCase))
                return HasIsoBaseMediaBox(stream, [IsoBaseMediaFtyp]);

            if (string.Equals(normalizedExt, "mov", StringComparison.OrdinalIgnoreCase))
                return HasIsoBaseMediaBox(stream, QuickTimeAtoms);

            if (string.Equals(normalizedExt, "avi", StringComparison.OrdinalIgnoreCase))
                return HasRiffContainer(stream, AviMarker);

            if (!PrefixMagicBytes.TryGetValue(normalizedExt, out var signatures))
                return true;

            var maxLen = signatures.Max(s => s.Length);
            var header = new byte[maxLen];
            var bytesRead = ReadExactUpTo(stream, header, maxLen);

            return signatures.Any(sig =>
                bytesRead >= sig.Length && sig.SequenceEqual(header.AsSpan(0, sig.Length).ToArray())
            );
        }
        finally
        {
            if (stream.CanSeek)
                stream.Position = originalPos;
        }
    }

    private static bool HasIsoBaseMediaBox(Stream stream, byte[][] validBoxes)
    {
        var header = new byte[12];
        var bytesRead = ReadExactUpTo(stream, header, header.Length);
        if (bytesRead < 12)
            return false;

        var boxType = header.AsSpan(4, 4);
        foreach (var box in validBoxes)
        {
            if (boxType.SequenceEqual(box))
                return true;
        }

        return false;
    }

    private static bool HasRiffContainer(Stream stream, byte[] fourCc)
    {
        var header = new byte[12];
        var bytesRead = ReadExactUpTo(stream, header, header.Length);
        return bytesRead >= 12
            && header.AsSpan(0, 4).SequenceEqual(RiffHeader)
            && header.AsSpan(8, 4).SequenceEqual(fourCc);
    }

    private static int ReadExactUpTo(Stream stream, byte[] buffer, int maxBytes)
    {
        var total = 0;
        while (total < maxBytes)
        {
            var read = stream.Read(buffer, total, maxBytes - total);
            if (read == 0)
                break;
            total += read;
        }

        return total;
    }
}
