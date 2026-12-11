using System.Reflection;
using Microsoft.Extensions.Configuration;
using QuestPDF.Drawing;
using QuestPDF.Infrastructure;
using SkiaSharp;

namespace Core.Infrastructure.Documents;

/// <summary>
/// Centralized, thread-safe registry for bundled OFL TrueType fonts (<c>Inter</c> for Latin
/// and <c>Cairo</c> for Arabic) used by QuestPDF and SkiaSharp across Linux and Windows hosts.
/// </summary>
public static class DocumentFontRegistry
{
    /// <summary>
    /// Canonical QuestPDF/SkiaSharp family name for bundled Latin UI/report text.
    /// </summary>
    public const string PrimaryLatinFontFamily = "Inter";

    /// <summary>
    /// Canonical QuestPDF/SkiaSharp family name for bundled Arabic RTL text.
    /// </summary>
    public const string PrimaryArabicFontFamily = "Cairo";

    private const string ResourcePrefix = "Core.Infrastructure.Documents.Fonts.";

    private static readonly string[] FontFileNames =
    [
        "Inter_18pt-Regular.ttf",
        "Inter_18pt-Medium.ttf",
        "Inter_18pt-SemiBold.ttf",
        "Inter_18pt-Bold.ttf",
        "Inter_18pt-Italic.ttf",
        "Inter_18pt-BoldItalic.ttf",
        "Cairo-Regular.ttf",
        "Cairo-Medium.ttf",
        "Cairo-SemiBold.ttf",
        "Cairo-Bold.ttf",
    ];

    /// <summary>
    /// Ordered QuestPDF fallback chain ensuring Latin renders in Inter and Arabic glyphs fall back cleanly to Cairo.
    /// </summary>
    public static string[] DefaultPdfFontFamilies { get; } =
    [PrimaryLatinFontFamily, "Inter 18pt", PrimaryArabicFontFamily];

    /// <summary>
    /// Ordered QuestPDF fallback chain prioritizing Cairo for Arabic RTL documents while preserving Inter for embedded Latin text.
    /// </summary>
    public static string[] ArabicFirstPdfFontFamilies { get; } =
    [PrimaryArabicFontFamily, PrimaryLatinFontFamily, "Inter 18pt"];

    private static readonly Lock InitLock = new();
    private static volatile bool _initialized;

    private static SKTypeface? _interRegular;
    private static SKTypeface? _interBold;
    private static SKTypeface? _cairoRegular;
    private static SKTypeface? _cairoBold;

    /// <summary>
    /// Indicates whether bundled fonts have been loaded and registered.
    /// </summary>
    public static bool IsInitialized => _initialized;

    /// <summary>
    /// Full manifest resource names of the bundled OFL font files.
    /// </summary>
    public static IReadOnlyList<string> RegisteredFontResources { get; } =
        Array.AsReadOnly(FontFileNames.Select(f => ResourcePrefix + f).ToArray());

    /// <summary>
    /// Registers all embedded OFL <c>Inter</c> and <c>Cairo</c> fonts with QuestPDF and SkiaSharp once at startup.
    /// Safe to invoke concurrently from multiple threads.
    /// </summary>
    public static void EnsureInitialized() => EnsureInitialized(null);

    /// <summary>
    /// Registers all embedded OFL <c>Inter</c> and <c>Cairo</c> fonts with QuestPDF and SkiaSharp once at startup,
    /// and configures the QuestPDF license from <paramref name="configuration"/> when supplied.
    /// Safe to invoke concurrently from multiple threads.
    /// </summary>
    public static void EnsureInitialized(IConfiguration? configuration)
    {
        if (configuration is not null)
        {
            QuestPdfLicenseInitializer.Configure(configuration);
        }

        if (_initialized)
        {
            return;
        }

        lock (InitLock)
        {
            if (_initialized)
            {
                return;
            }

            QuestPdfLicenseInitializer.Configure(configuration);

            var assembly = typeof(DocumentFontRegistry).Assembly;

            foreach (var fileName in FontFileNames)
            {
                var resourceName = ResourcePrefix + fileName;
                var fontBytes = ReadEmbeddedFontBytes(assembly, resourceName);

                // Register with QuestPDF under both its native family metadata and, for Inter 18pt,
                // the canonical "Inter" alias so callers do not have to hardcode optical-size names.
                using (var nativeStream = new MemoryStream(fontBytes, writable: false))
                {
                    FontManager.RegisterFont(nativeStream);
                }

                if (fileName.StartsWith("Inter_", StringComparison.Ordinal))
                {
                    using var aliasStream = new MemoryStream(fontBytes, writable: false);
                    FontManager.RegisterFontWithCustomName(PrimaryLatinFontFamily, aliasStream);
                }

                switch (fileName)
                {
                    case "Inter_18pt-Regular.ttf":
                        _interRegular = CreateSkiaTypeface(fontBytes, resourceName);
                        break;
                    case "Inter_18pt-Bold.ttf":
                        _interBold = CreateSkiaTypeface(fontBytes, resourceName);
                        break;
                    case "Cairo-Regular.ttf":
                        _cairoRegular = CreateSkiaTypeface(fontBytes, resourceName);
                        break;
                    case "Cairo-Bold.ttf":
                        _cairoBold = CreateSkiaTypeface(fontBytes, resourceName);
                        break;
                }
            }

            if (
                _interRegular is null
                || _interBold is null
                || _cairoRegular is null
                || _cairoBold is null
            )
            {
                throw new InvalidOperationException(
                    "One or more required SkiaSharp typefaces failed to initialize from embedded fonts."
                );
            }

            _initialized = true;
        }
    }

    /// <summary>
    /// Returns a long-lived, bundled <see cref="SKTypeface"/> without relying on host OS fonts.
    /// Callers MUST NOT dispose the returned shared instance.
    /// </summary>
    public static SKTypeface GetSkiaTypeface(bool bold = false, bool preferArabic = false)
    {
        EnsureInitialized();

        if (preferArabic)
        {
            return (bold ? _cairoBold : _cairoRegular) ?? SKTypeface.Default;
        }

        return (bold ? _interBold : _interRegular) ?? SKTypeface.Default;
    }

    /// <summary>
    /// Selects the bundled <see cref="SKTypeface"/> appropriate for <paramref name="text"/>,
    /// switching to <c>Cairo</c> when Arabic characters are present and <c>Inter</c> otherwise.
    /// Callers MUST NOT dispose the returned shared instance.
    /// </summary>
    public static SKTypeface GetSkiaTypefaceForText(string? text, bool bold = false) =>
        GetSkiaTypeface(bold: bold, preferArabic: ContainsArabicScript(text));

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="text"/> contains any Arabic script code point.
    /// </summary>
    public static bool ContainsArabicScript(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        foreach (var ch in text)
        {
            if (
                (ch >= '\u0600' && ch <= '\u06FF')
                || (ch >= '\u0750' && ch <= '\u077F')
                || (ch >= '\u08A0' && ch <= '\u08FF')
                || (ch >= '\uFB50' && ch <= '\uFDFF')
                || (ch >= '\uFE70' && ch <= '\uFEFF')
            )
            {
                return true;
            }
        }

        return false;
    }

    private static byte[] ReadEmbeddedFontBytes(Assembly assembly, string resourceName)
    {
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException(
                $"Embedded font resource '{resourceName}' was not found in assembly '{assembly.GetName().Name}'."
            );

        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        var bytes = ms.ToArray();

        if (!HasValidFontSignature(bytes))
        {
            throw new InvalidOperationException(
                $"Embedded font resource '{resourceName}' does not have a valid TrueType/OpenType header."
            );
        }

        return bytes;
    }

    private static bool HasValidFontSignature(byte[] bytes)
    {
        if (bytes.Length < 4)
        {
            return false;
        }

        // TrueType (0x00010000), TrueType Mac ('true'), OpenType CFF ('OTTO'), or Collection ('ttcf')
        return (bytes[0] == 0x00 && bytes[1] == 0x01 && bytes[2] == 0x00 && bytes[3] == 0x00)
            || (
                bytes[0] == (byte)'O'
                && bytes[1] == (byte)'T'
                && bytes[2] == (byte)'T'
                && bytes[3] == (byte)'O'
            )
            || (
                bytes[0] == (byte)'t'
                && bytes[1] == (byte)'r'
                && bytes[2] == (byte)'u'
                && bytes[3] == (byte)'e'
            )
            || (
                bytes[0] == (byte)'t'
                && bytes[1] == (byte)'t'
                && bytes[2] == (byte)'c'
                && bytes[3] == (byte)'f'
            );
    }

    private static SKTypeface CreateSkiaTypeface(byte[] fontBytes, string resourceName)
    {
        using var data = SKData.CreateCopy(fontBytes);
        return SKTypeface.FromData(data)
            ?? throw new InvalidOperationException(
                $"SkiaSharp failed to load typeface from embedded font '{resourceName}'."
            );
    }
}
