using System.Globalization;
using Core.Application.Abstractions;
using Core.Application.Documents;
using DataTransfer.Application.Abstractions;
using DataTransfer.Application.Configuration;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// Resolves tenant branding context for reports and transactional documents using
/// <see cref="ITenantInfoResolver"/>, existing <c>Tenancy.Logo.Enabled</c> / <c>Tenancy.Branding.Enabled</c>
/// feature flags, blob-first internal logo retrieval (zero arbitrary external HTTP fetches),
/// per-tenant <see cref="IMemoryCache"/> caching, WCAG 2.1 contrast enforcement, and strict
/// non-leaking white-label monogram fallback.
/// </summary>
public sealed class DocumentBrandContextResolver : IDocumentBrandContextResolver
{
    private const int MaxLogoBytes = 2 * 1024 * 1024;
    private static readonly string[] LogoBlobContainers = ["tenant-logo", "tenant-logos"];

    private sealed record CachedTenantBrandingSnapshot(
        string TenantName,
        string CompanyDisplayName,
        string? PrimaryColor,
        string? SecondaryColor,
        byte[]? LogoBytes,
        string? LogoMimeType,
        bool IsInternal
    );

    private readonly IFeatureChecker _featureChecker;
    private readonly ITenantInfoResolver? _tenantInfoResolver;
    private readonly IBlobStorage? _blobStorage;
    private readonly IFileService? _fileService;
    private readonly IMemoryCache? _cache;
    private readonly DataTransferOptions _options;
    private readonly ILogger<DocumentBrandContextResolver> _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="DocumentBrandContextResolver"/>.
    /// </summary>
    public DocumentBrandContextResolver(
        IFeatureChecker featureChecker,
        ILogger<DocumentBrandContextResolver> logger,
        ITenantInfoResolver? tenantInfoResolver = null,
        IBlobStorage? blobStorage = null,
        IFileService? fileService = null,
        IMemoryCache? cache = null,
        IOptions<DataTransferOptions>? options = null
    )
    {
        _featureChecker = featureChecker;
        _logger = logger;
        _tenantInfoResolver = tenantInfoResolver;
        _blobStorage = blobStorage;
        _fileService = fileService;
        _cache = cache;
        _options = options?.Value ?? new DataTransferOptions();
    }

    /// <inheritdoc />
    public async Task<DocumentBrandContext> ResolveAsync(
        Guid tenantId,
        string? locale = "en",
        bool preferTenantBranding = true,
        CancellationToken ct = default
    )
    {
        var normalizedLocale = NormalizeLocale(locale);
        var isRtl = normalizedLocale.StartsWith("ar", StringComparison.OrdinalIgnoreCase);

        if (tenantId == Guid.Empty || !preferTenantBranding)
        {
            return DocumentBrandContext.CreateScripeDefault(normalizedLocale);
        }

        var logoEnabled = await _featureChecker.IsEnabledAsync(
            tenantId,
            "Tenancy.Logo.Enabled",
            ct
        );
        var brandingEnabled = await _featureChecker.IsEnabledAsync(
            tenantId,
            "Tenancy.Branding.Enabled",
            ct
        );

        var snapshot = await GetOrLoadTenantSnapshotAsync(tenantId, includeLogo: logoEnabled, ct);

        if (!logoEnabled && !brandingEnabled)
        {
            return DocumentBrandContext.CreateScripeDefault(
                normalizedLocale,
                tenantName: snapshot?.TenantName
            );
        }

        var displayName = ResolveSafeDisplayName(snapshot, isWhiteLabel: brandingEnabled);

        if (brandingEnabled)
        {
            var primaryHex = EnsureReadableHeaderPrimary(
                snapshot?.PrimaryColor,
                NexusDocumentPalette.VoidHex
            );
            var accentHex = NormalizeHexOrFallback(
                snapshot?.SecondaryColor,
                NexusDocumentPalette.SignalLimeHex
            );
            var lightAccentTextHex = EnsureReadableOnLight(
                snapshot?.SecondaryColor ?? snapshot?.PrimaryColor,
                NexusDocumentPalette.LightGroundHex,
                NexusDocumentPalette.LightAccentTextHex
            );

            return new DocumentBrandContext(
                Mode: DocumentBrandingMode.TenantWhiteLabel,
                TenantName: snapshot?.TenantName ?? displayName,
                CompanyDisplayName: displayName,
                LogoBytes: logoEnabled ? snapshot?.LogoBytes : null,
                LogoMimeType: logoEnabled ? snapshot?.LogoMimeType : null,
                PrimaryHex: primaryHex,
                AccentHex: accentHex,
                LightAccentTextHex: lightAccentTextHex,
                Locale: normalizedLocale,
                IsRtl: isRtl,
                FooterText: displayName,
                ShowScripeFooterMark: false
            );
        }

        // Co-branded mode: Tenancy.Logo.Enabled == true, Tenancy.Branding.Enabled == false
        return new DocumentBrandContext(
            Mode: DocumentBrandingMode.CoBranded,
            TenantName: snapshot?.TenantName ?? displayName,
            CompanyDisplayName: displayName,
            LogoBytes: snapshot?.LogoBytes,
            LogoMimeType: snapshot?.LogoMimeType,
            PrimaryHex: NexusDocumentPalette.VoidHex,
            AccentHex: NexusDocumentPalette.SignalLimeHex,
            LightAccentTextHex: NexusDocumentPalette.LightAccentTextHex,
            Locale: normalizedLocale,
            IsRtl: isRtl,
            FooterText: isRtl
                ? $"{displayName} • مدعوم من SCRIPE"
                : $"{displayName} • Powered by SCRIPE",
            ShowScripeFooterMark: true
        );
    }

    private async Task<CachedTenantBrandingSnapshot?> GetOrLoadTenantSnapshotAsync(
        Guid tenantId,
        bool includeLogo,
        CancellationToken ct
    )
    {
        var cacheMinutes = Math.Clamp(_options.BrandContextCacheMinutes, 0, 1_440);
        var cacheKey = $"datatransfer:brand:{tenantId:N}:logo:{(includeLogo ? 1 : 0)}";

        if (
            _cache is not null
            && cacheMinutes > 0
            && _cache.TryGetValue(cacheKey, out CachedTenantBrandingSnapshot? cached)
        )
        {
            return cached;
        }

        if (_tenantInfoResolver is null)
        {
            return null;
        }

        var info = await _tenantInfoResolver.GetByIdAsync(tenantId, ct);
        if (info is null)
        {
            return null;
        }

        byte[]? logoBytes = null;
        string? logoMimeType = null;
        if (includeLogo && !string.IsNullOrWhiteSpace(info.LogoUrl))
        {
            (logoBytes, logoMimeType) = await TryLoadInternalLogoAsync(info.LogoUrl, tenantId, ct);
        }

        var companyName = !string.IsNullOrWhiteSpace(info.CompanyName)
            ? info.CompanyName.Trim()
            : info.Name.Trim();

        var snapshot = new CachedTenantBrandingSnapshot(
            TenantName: info.Name.Trim(),
            CompanyDisplayName: companyName,
            PrimaryColor: info.PrimaryColor,
            SecondaryColor: info.SecondaryColor,
            LogoBytes: logoBytes,
            LogoMimeType: logoMimeType,
            IsInternal: info.IsInternal
        );

        if (_cache is not null && cacheMinutes > 0)
        {
            _cache.Set(
                cacheKey,
                snapshot,
                new MemoryCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(cacheMinutes),
                    Size = 1,
                }
            );
        }

        return snapshot;
    }

    private async Task<(byte[]? Bytes, string? MimeType)> TryLoadInternalLogoAsync(
        string logoUrl,
        Guid tenantId,
        CancellationToken ct
    )
    {
        var trimmed = logoUrl.Trim();
        if (
            string.IsNullOrEmpty(trimmed)
            || trimmed.Contains("..", StringComparison.Ordinal)
            || trimmed.Contains('\\')
            || trimmed.Any(char.IsControl)
        )
        {
            return (null, null);
        }

        // 1. Blob-first internal retrieval (no external HTTP calls)
        if (_blobStorage is not null && TryExtractLogoBlobFileName(trimmed, out var fileName))
        {
            foreach (var container in LogoBlobContainers)
            {
                try
                {
                    await using var blobStream = await _blobStorage.DownloadAsync(
                        container,
                        fileName,
                        ct
                    );
                    if (blobStream is not null)
                    {
                        var validated = await ReadAndValidateLogoStreamAsync(blobStream, ct);
                        if (validated.Bytes is not null)
                        {
                            return validated;
                        }
                    }
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(
                        ex,
                        "Blob logo lookup failed for tenant {TenantId} in container {Container}.",
                        tenantId,
                        container
                    );
                }
            }
        }

        // 2. Internal FileService retrieval (FileService.LoadFileAsync enforces local FileHost confinement
        //    and allowed first-party cloud hosts only — arbitrary external URLs are rejected).
        if (_fileService is not null)
        {
            try
            {
                var fileContent = await _fileService.LoadFileAsync(trimmed, ct);
                if (fileContent is not null)
                {
                    var validated = ValidateLogoBytes(fileContent.Content);
                    if (validated.Bytes is not null)
                    {
                        return validated;
                    }
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogDebug(
                    ex,
                    "FileService logo lookup failed for tenant {TenantId}.",
                    tenantId
                );
            }
        }

        return (null, null);
    }

    private static bool TryExtractLogoBlobFileName(string logoUrl, out string fileName)
    {
        fileName = string.Empty;

        string pathPart = logoUrl;
        if (
            logoUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || logoUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
        )
        {
            if (!Uri.TryCreate(logoUrl, UriKind.Absolute, out var uri))
                return false;
            pathPart = Uri.UnescapeDataString(uri.AbsolutePath);
        }

        var segments = pathPart.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0)
            return false;

        var candidate = segments[^1];
        if (
            string.IsNullOrWhiteSpace(candidate)
            || candidate is "." or ".."
            || candidate.Contains(':')
        )
        {
            return false;
        }

        // Only treat paths targeting tenant logo folders or bare safe filenames as blob keys
        var hasLogoSegment = segments.Any(s =>
            s.Equals("tenant-logos", StringComparison.OrdinalIgnoreCase)
            || s.Equals("tenant-logo", StringComparison.OrdinalIgnoreCase)
        );
        if (segments.Length > 1 && !hasLogoSegment)
        {
            return false;
        }

        fileName = candidate;
        return true;
    }

    private static async Task<(byte[]? Bytes, string? MimeType)> ReadAndValidateLogoStreamAsync(
        Stream stream,
        CancellationToken ct
    )
    {
        using var ms = new MemoryStream();
        var buffer = new byte[16 * 1024];
        var total = 0;
        int read;
        while ((read = await stream.ReadAsync(buffer, ct)) > 0)
        {
            total += read;
            if (total > MaxLogoBytes)
            {
                return (null, null);
            }
            ms.Write(buffer, 0, read);
        }

        return ValidateLogoBytes(ms.ToArray());
    }

    private static (byte[]? Bytes, string? MimeType) ValidateLogoBytes(byte[]? bytes)
    {
        if (bytes is null || bytes.Length < 12 || bytes.Length > MaxLogoBytes)
            return (null, null);

        // PNG
        if (
            bytes[0] == 0x89
            && bytes[1] == 0x50
            && bytes[2] == 0x4E
            && bytes[3] == 0x47
            && bytes[4] == 0x0D
            && bytes[5] == 0x0A
            && bytes[6] == 0x1A
            && bytes[7] == 0x0A
        )
        {
            return (bytes, "image/png");
        }

        // JPEG
        if (bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
        {
            return (bytes, "image/jpeg");
        }

        // WEBP (RIFF....WEBP)
        if (
            bytes[0] == 'R'
            && bytes[1] == 'I'
            && bytes[2] == 'F'
            && bytes[3] == 'F'
            && bytes[8] == 'W'
            && bytes[9] == 'E'
            && bytes[10] == 'B'
            && bytes[11] == 'P'
        )
        {
            return (bytes, "image/webp");
        }

        // GIF
        if (
            bytes[0] == 'G'
            && bytes[1] == 'I'
            && bytes[2] == 'F'
            && bytes[3] == '8'
            && (bytes[4] == '7' || bytes[4] == '9')
            && bytes[5] == 'a'
        )
        {
            return (bytes, "image/gif");
        }

        return (null, null);
    }

    private static string ResolveSafeDisplayName(
        CachedTenantBrandingSnapshot? snapshot,
        bool isWhiteLabel
    )
    {
        var raw = !string.IsNullOrWhiteSpace(snapshot?.CompanyDisplayName)
            ? snapshot.CompanyDisplayName
            : snapshot?.TenantName;

        if (isWhiteLabel)
        {
            if (
                string.IsNullOrWhiteSpace(raw)
                || (
                    raw.Equals("SCRIPE", StringComparison.OrdinalIgnoreCase)
                    && snapshot?.IsInternal != true
                )
            )
            {
                return "Organization";
            }

            return raw.Trim();
        }

        return string.IsNullOrWhiteSpace(raw) ? "SCRIPE" : raw.Trim();
    }

    private static string NormalizeLocale(string? locale) =>
        !string.IsNullOrWhiteSpace(locale)
        && locale.Trim().StartsWith("ar", StringComparison.OrdinalIgnoreCase)
            ? "ar"
            : "en";

    private static string NormalizeHexOrFallback(string? hex, string fallbackHex) =>
        TryParseHexRgb(hex, out var r, out var g, out var b) ? $"#{r:X2}{g:X2}{b:X2}" : fallbackHex;

    private static string EnsureReadableHeaderPrimary(string? candidateHex, string fallbackHex)
    {
        var normalized = NormalizeHexOrFallback(candidateHex, fallbackHex);
        // Header banner uses crisp white text (#FFFFFF) or high-contrast ink; require >= 4.5:1 against white or dark.
        if (
            GetContrastRatio(normalized, NexusDocumentPalette.SurfaceWhiteHex) >= 4.5
            || GetContrastRatio(normalized, NexusDocumentPalette.VoidHex) >= 4.5
        )
        {
            return normalized;
        }

        return fallbackHex;
    }

    private static string EnsureReadableOnLight(
        string? candidateHex,
        string lightSurfaceHex,
        string fallbackHex
    )
    {
        var normalized = NormalizeHexOrFallback(candidateHex, fallbackHex);
        if (
            GetContrastRatio(normalized, lightSurfaceHex) >= 4.5
            && GetContrastRatio(normalized, NexusDocumentPalette.SurfaceWhiteHex) >= 4.5
        )
        {
            return normalized;
        }

        if (!TryParseHexRgb(normalized, out var r, out var g, out var b))
            return fallbackHex;

        for (var step = 1; step <= 16; step++)
        {
            var factor = 1.0 - (step * 0.055);
            if (factor <= 0.1)
                break;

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

    private static bool TryParseHexRgb(string? hex, out byte r, out byte g, out byte b)
    {
        r = 0;
        g = 0;
        b = 0;
        if (string.IsNullOrWhiteSpace(hex))
            return false;

        var span = hex.AsSpan().Trim();
        if (span.StartsWith("#"))
            span = span[1..];

        if (span.Length == 3)
        {
            return byte.TryParse(
                    [span[0], span[0]],
                    NumberStyles.HexNumber,
                    CultureInfo.InvariantCulture,
                    out r
                )
                && byte.TryParse(
                    [span[1], span[1]],
                    NumberStyles.HexNumber,
                    CultureInfo.InvariantCulture,
                    out g
                )
                && byte.TryParse(
                    [span[2], span[2]],
                    NumberStyles.HexNumber,
                    CultureInfo.InvariantCulture,
                    out b
                );
        }

        if (span.Length != 6)
            return false;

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

    private static double GetContrastRatio(string hexA, string hexB)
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
