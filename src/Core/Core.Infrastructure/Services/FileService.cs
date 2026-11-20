using System.Text;
using System.Xml;
using System.Xml.Linq;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Infrastructure.Settings;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.Services;

/// <summary>
/// File service implementation for local file storage.
/// </summary>
public sealed class FileService : IFileService
{
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<FileService> _logger;
    private readonly Dictionary<string, FileSettings> _schemeSettings;
    private readonly IBlobStorage _blobStorage;
    private readonly BlobStorageSettings _blobStorageSettings;

    public FileService(
        IWebHostEnvironment environment,
        IOptionsMonitor<FileSettings> imageSettings,
        ILogger<FileService> logger,
        Microsoft.Extensions.Configuration.IConfiguration configuration,
        IBlobStorage blobStorage,
        IOptions<BlobStorageSettings> blobStorageSettings
    )
    {
        _environment = environment;
        _logger = logger;
        _blobStorage = blobStorage;
        _blobStorageSettings = blobStorageSettings.Value;

        var profileSettings =
            configuration.GetSection("ProfileImageSettings").Get<FileSettings>()
            ?? configuration.GetSection("AdminImageSettings").Get<FileSettings>()
            ?? new FileSettings
            {
                StoragePath = "FileHost/profile-images",
                RequestPath = "/api/files/profile-images",
                AllowedExtensions = ["jpg", "jpeg", "png", "webp", "gif"],
                MaxFileSizeMb = 3,
            };

        // Enforce unified profile-images directory path
        if (
            profileSettings.StoragePath == "FileHost/admins-images"
            || string.IsNullOrEmpty(profileSettings.StoragePath)
        )
        {
            profileSettings.StoragePath = "FileHost/profile-images";
        }
        if (
            profileSettings.RequestPath == "/api/files/admin-images"
            || string.IsNullOrEmpty(profileSettings.RequestPath)
        )
        {
            profileSettings.RequestPath = "/api/files/profile-images";
        }

        // Default settings - can be extended via DI
        _schemeSettings = new Dictionary<string, FileSettings>(StringComparer.OrdinalIgnoreCase)
        {
            ["image"] = new FileSettings
            {
                StoragePath = "FileHost/images",
                RequestPath = "/api/files/images",
                AllowedExtensions = ["jpg", "jpeg", "png", "gif", "webp"],
                MaxFileSizeMb = 10,
            },
            ["tenant-logo"] =
                configuration.GetSection("TenantLogoSettings").Get<FileSettings>()
                ?? new FileSettings
                {
                    StoragePath = "FileHost/TenantLogos",
                    RequestPath = "api/files/tenant-logos",
                    AllowedExtensions = ["jpg", "jpeg", "png", "webp", "gif", "svg"],
                    MaxFileSizeMb = 10,
                },
            ["profile-image"] = profileSettings,
            ["admin-image"] = profileSettings,
            ["video"] = new FileSettings
            {
                StoragePath = "FileHost/videos",
                RequestPath = "/api/files/videos",
                AllowedExtensions = ["mp4", "webm", "mov", "avi"],
                MaxFileSizeMb = 10240, // 10GB
            },
            ["pdf"] = new FileSettings
            {
                StoragePath = "FileHost/pdfs",
                RequestPath = "/api/files/pdfs",
                AllowedExtensions = ["pdf"],
                MaxFileSizeMb = 100,
            },
            ["document"] = new FileSettings
            {
                StoragePath = "FileHost/documents",
                RequestPath = "/api/files/documents",
                AllowedExtensions = ["pdf", "doc", "docx", "xls", "xlsx", "pptx"],
                MaxFileSizeMb = 100,
            },
            ["email-images"] = new FileSettings
            {
                StoragePath = "FileHost/email-images",
                RequestPath = "/api/files/email-images",
                AllowedExtensions = ["png", "jpg", "jpeg", "gif", "svg", "webp"],
                MaxFileSizeMb = 5,
            },
            ["email-attachments"] = new FileSettings
            {
                StoragePath = "FileHost/email-attachments",
                RequestPath = "/api/files/email-attachments",
                AllowedExtensions = ["pdf", "doc", "docx", "xls", "xlsx", "png", "jpg", "jpeg"],
                MaxFileSizeMb = 10,
            },
        };
    }

    private static readonly HashSet<string> PublicSchemes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image",
        "tenant-logo",
        "profile-image",
        "admin-image",
        "video",
        "email-images",
        "email-attachments",
    };

    private bool IsPublicScheme(string scheme) => PublicSchemes.Contains(scheme);

    private bool IsCloudUrl(string path) =>
        !string.IsNullOrEmpty(path)
        && (
            path.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
        );

    private (string Container, string FileName)? ParseUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return null;
        }

        var path = Uri.UnescapeDataString(uri.AbsolutePath).Trim('/');
        var parts = path.Split('/');

        if (parts.Length < 2)
        {
            return null;
        }

        var startIndex = 0;
        if (
            !string.IsNullOrEmpty(_blobStorageSettings.BucketName)
            && parts[0].Equals(_blobStorageSettings.BucketName, StringComparison.OrdinalIgnoreCase)
        )
        {
            startIndex = 1;
        }

        if (parts.Length - startIndex < 2)
        {
            return null;
        }

        var container = parts[startIndex];
        var fileName = string.Join("/", parts.Skip(startIndex + 1));

        return (container, fileName);
    }

    public async Task<string> SaveFileAsync(
        Stream stream,
        string fileName,
        string scheme,
        string? preferredFileName = null,
        CancellationToken cancellationToken = default
    )
    {
        var settings = GetSettings(scheme);
        var extension = Path.GetExtension(fileName).TrimStart('.').ToLowerInvariant();

        // Validate extension
        if (settings.AllowedExtensions != null && !settings.AllowedExtensions.Contains(extension))
        {
            throw new InvalidOperationException(
                $"File type '{extension}' is not allowed for scheme '{scheme}'"
            );
        }

        // Preferred names are supplied by callers and some are derived from
        // usernames or tenant codes. Keep them to one path component before
        // either local storage or a blob provider receives the object key.
        if (!string.IsNullOrEmpty(preferredFileName) && !IsSafePreferredFileName(preferredFileName))
        {
            throw new InvalidOperationException("Preferred file name must be a single file name.");
        }

        // Validate size
        if (stream.Length > settings.MaxFileSizeBytes)
        {
            throw new InvalidOperationException(
                $"File size exceeds maximum of {settings.MaxFileSizeMb}MB"
            );
        }

        // S0.12: Magic-byte validation — ensure file content matches declared extension
        if (stream.CanSeek)
        {
            var originalPos = stream.Position;
            if (!ValidateMagicBytes(stream, extension))
            {
                throw new InvalidOperationException(
                    $"File content does not match declared extension '.{extension}'. File may be malicious."
                );
            }
            stream.Position = originalPos;
        }

        // S0.11: SVG is the one accepted upload whose content executes in a browser, and being a
        // text format it has no magic-byte signature ValidateMagicBytes could check. Sanitize
        // before the bytes reach storage — once written, the file is served as image/svg+xml and
        // nothing downstream inspects it again.
        var contentStream =
            extension == "svg"
                ? await CreateSanitizedSvgStreamAsync(stream, cancellationToken)
                : stream;

        // Generate filename
        // If preferredFileName is provided, use it. Otherwise generate unique ID.
        var uniqueFileName = !string.IsNullOrEmpty(preferredFileName)
            ? preferredFileName
            : $"{Guid.NewGuid():N}.{extension}";

        // Routing to Cloud Storage
        if (!_blobStorageSettings.Provider.Equals("local", StringComparison.OrdinalIgnoreCase))
        {
            if (IsPublicScheme(scheme))
            {
                _logger.LogInformation(
                    "Uploading public file {FileName} to Cloud storage ({Provider}) under scheme '{Scheme}'",
                    fileName,
                    _blobStorageSettings.Provider,
                    scheme
                );
                var contentType = GetContentType("." + extension);
                return await _blobStorage.UploadAsync(
                    scheme,
                    uniqueFileName,
                    contentStream,
                    contentType,
                    cancellationToken
                );
            }
            else
            {
                // Sensitive scheme - fallback locally and log a warning
                // TODO: Integrate private/sensitive cloud storage bucket/provider in the future
                _logger.LogWarning(
                    "Scheme '{Scheme}' is private/sensitive. Routing to local disk storage fallback. Dangerous in multi-instance cloud deployments.",
                    scheme
                );
            }
        }

        var relativePath = Path.Combine(settings.StoragePath!, uniqueFileName);
        var absolutePath = GetAbsolutePath(relativePath);

        // Ensure directory exists
        var directory = Path.GetDirectoryName(absolutePath)!;
        Directory.CreateDirectory(directory);

        // Save file
        await using var fileStream = new FileStream(absolutePath, FileMode.Create);
        await contentStream.CopyToAsync(fileStream, cancellationToken);

        _logger.LogInformation("Saved file {FileName} to {Path}", fileName, relativePath);

        // Return URL path
        return $"{settings.RequestPath}/{uniqueFileName}";
    }

    private static bool IsSafePreferredFileName(string fileName) =>
        fileName is not "." and not ".."
        && !Path.IsPathRooted(fileName)
        && !fileName.Contains('/')
        && !fileName.Contains('\\')
        && !fileName.Contains(':')
        && !fileName.Any(char.IsControl);

    public async Task DeleteFileAsync(
        string filePath,
        CancellationToken cancellationToken = default
    )
    {
        if (IsCloudUrl(filePath))
        {
            var parsed = ParseUrl(filePath);
            if (parsed != null)
            {
                await _blobStorage.DeleteAsync(
                    parsed.Value.Container,
                    parsed.Value.FileName,
                    cancellationToken
                );
                _logger.LogInformation("Deleted cloud file {Path}", filePath);
                return;
            }
        }

        var absolutePath = GetAbsolutePath(filePath);

        if (File.Exists(absolutePath))
        {
            File.Delete(absolutePath);
            _logger.LogInformation("Deleted file {Path}", filePath);
        }
    }

    public async Task<bool> FileExistsAsync(
        string filePath,
        CancellationToken cancellationToken = default
    )
    {
        if (IsCloudUrl(filePath))
        {
            var parsed = ParseUrl(filePath);
            if (parsed != null)
            {
                return await _blobStorage.ExistsAsync(
                    parsed.Value.Container,
                    parsed.Value.FileName,
                    cancellationToken
                );
            }
            return false;
        }

        var absolutePath = GetAbsolutePath(filePath);
        return File.Exists(absolutePath);
    }

    public string GetAbsolutePath(string relativePath)
    {
        // Normalize slashes
        relativePath = relativePath.Replace('\\', '/');

        // Handle legacy admin-images request path
        if (relativePath.StartsWith("/api/files/admin-images", StringComparison.OrdinalIgnoreCase))
        {
            relativePath =
                "FileHost/profile-images"
                + relativePath.Substring("/api/files/admin-images".Length);
        }
        else if (
            relativePath.StartsWith("api/files/admin-images", StringComparison.OrdinalIgnoreCase)
        )
        {
            relativePath =
                "FileHost/profile-images" + relativePath.Substring("api/files/admin-images".Length);
        }
        else
        {
            // Remove URL prefix if present
            foreach (var settings in _schemeSettings.Values)
            {
                if (
                    !string.IsNullOrEmpty(settings.RequestPath)
                    && relativePath.StartsWith(
                        settings.RequestPath,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    relativePath = relativePath.Replace(
                        settings.RequestPath,
                        settings.StoragePath!,
                        StringComparison.OrdinalIgnoreCase
                    );
                    break;
                }
            }
        }

        // Clean up any leading slashes to prevent absolute path issues during Path.Combine
        var cleanPath = relativePath.TrimStart('/');

        return Path.Combine(_environment.ContentRootPath, cleanPath);
    }

    /// <inheritdoc />
    public async Task<FileContent?> LoadFileAsync(
        string fileUrl,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            if (IsCloudUrl(fileUrl))
            {
                var parsed = ParseUrl(fileUrl);
                if (parsed != null)
                {
                    var stream = await _blobStorage.DownloadAsync(
                        parsed.Value.Container,
                        parsed.Value.FileName,
                        cancellationToken
                    );
                    if (stream == null)
                    {
                        return null;
                    }

                    using var ms = new MemoryStream();
                    await stream.CopyToAsync(ms, cancellationToken);
                    var cloudContent = ms.ToArray();
                    var cloudExt = Path.GetExtension(parsed.Value.FileName).ToLowerInvariant();
                    var cloudContentType = GetContentType(cloudExt);

                    return new FileContent(parsed.Value.FileName, cloudContent, cloudContentType);
                }
                return null;
            }

            // Extract relative path from URL
            var relativePath = fileUrl.TrimStart('/');
            if (Uri.TryCreate(fileUrl, UriKind.Absolute, out var uri))
            {
                relativePath = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'));
            }

            // Legacy shape: "files/{dir}/{name}" is already relative to FileHost on disk.
            if (relativePath.StartsWith("files/", StringComparison.OrdinalIgnoreCase))
            {
                relativePath = "FileHost/" + relativePath["files/".Length..];
            }

            // GetAbsolutePath owns the one correct RequestPath -> StoragePath mapping — the same
            // one SaveFileAsync hands back URLs for, and the one DeleteFileAsync/FileExistsAsync
            // already resolve through. Re-deriving it here by hand is what made
            // "/api/files/email-attachments/x.pdf" resolve to "FileHost/api/files/..." and never
            // be found, silently dropping every legitimate email attachment. Its scheme matching
            // only recognizes a RequestPath in the exact configured leading-slash shape, so
            // normalize before the lookup — the same normalization DownloadService.GetFullPath
            // applies for the same reason.
            var lookupPath = relativePath.StartsWith('/') ? relativePath : "/" + relativePath;

            var fileHostRoot = Path.GetFullPath(
                Path.Combine(_environment.ContentRootPath, "FileHost")
            );

            // GetAbsolutePath builds its result with Path.Combine, which neither resolves ".."
            // segments nor keeps the base path when handed a drive-qualified or rooted value, so
            // the guard below must run against the canonicalized path.
            var filePath = Path.GetFullPath(GetAbsolutePath(lookupPath));

            // S0.2: Prevent path traversal — ensure resolved path stays within FileHost
            if (
                !filePath.StartsWith(
                    fileHostRoot + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase
                ) && !filePath.Equals(fileHostRoot, StringComparison.OrdinalIgnoreCase)
            )
            {
                _logger.LogWarning(
                    "Path traversal attempt blocked: {Url} resolved to {Path}",
                    fileUrl,
                    filePath
                );
                return null;
            }

            if (!File.Exists(filePath))
            {
                _logger.LogWarning("File not found at {Path} for URL {Url}", filePath, fileUrl);
                return null;
            }

            var fileName = Path.GetFileName(filePath);
            var content = await File.ReadAllBytesAsync(filePath, cancellationToken);
            var ext = Path.GetExtension(fileName).ToLowerInvariant();
            var contentType = GetContentType(ext);

            return new FileContent(fileName, content, contentType);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load file from URL: {Url}", fileUrl);
            return null;
        }
    }

    /// <inheritdoc />
    public string GetContentType(string extension)
    {
        return extension.ToLowerInvariant() switch
        {
            ".pdf" => "application/pdf",
            ".doc" => "application/msword",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ".xls" => "application/vnd.ms-excel",
            ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            ".pptx" => "application/vnd.openxmlformats-officedocument.presentationml.presentation",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".gif" => "image/gif",
            ".svg" => "image/svg+xml",
            ".webp" => "image/webp",
            ".zip" => "application/zip",
            ".txt" => "text/plain",
            ".csv" => "text/csv",
            _ => "application/octet-stream",
        };
    }

    /// <inheritdoc />
    public string SanitizeFileName(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            return "file";

        // Replace spaces with dashes
        var result = fileName.Replace(' ', '-');

        // Remove characters that are invalid for file systems
        // Keep generated basenames portable across Windows/Linux. Path's
        // invalid-character list is platform-specific and may omit the other
        // platform's path separators when locks/artifacts move between hosts.
        var invalidChars = Path.GetInvalidFileNameChars()
            .Concat(new[] { '/', '\\', ':' })
            .Distinct();
        foreach (var c in invalidChars)
        {
            result = result.Replace(c, '-');
        }

        // Collapse consecutive dashes
        while (result.Contains("--"))
            result = result.Replace("--", "-");

        // Trim dashes from edges
        result = result.Trim('-');

        // Limit length to prevent path-too-long issues
        if (result.Length > 100)
            result = result[..100].TrimEnd('-');

        return string.IsNullOrWhiteSpace(result) ? "file" : result;
    }

    /// <inheritdoc />
    public string GenerateUniqueFileName(string originalFileName)
    {
        var ext = Path.GetExtension(originalFileName);
        var nameWithoutExt = Path.GetFileNameWithoutExtension(originalFileName);
        var sanitized = SanitizeFileName(nameWithoutExt);
        var uniquePrefix = Guid.NewGuid().ToString("N")[..8];
        return $"{uniquePrefix}_{sanitized}{ext}";
    }

    private FileSettings GetSettings(string scheme)
    {
        if (_schemeSettings.TryGetValue(scheme.ToLowerInvariant(), out var settings))
        {
            return settings;
        }

        // Secure-by-default: Do not allow unknown schemes
        throw new InvalidOperationException(
            $"Unknown file scheme '{scheme}'. Allowed schemes: {string.Join(", ", _schemeSettings.Keys)}"
        );
    }

    // ═══════════════════════════════════════════════════════════════
    // S0.11: SVG Sanitization
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Reads an SVG upload, runs it through <see cref="SanitizeSvgContent"/>, and returns a
    /// stream over the sanitized bytes for the caller to store in place of the original.
    /// </summary>
    /// <remarks>
    /// Content that does not parse as XML is rejected rather than stored unsanitized. That
    /// includes SVGs carrying a DOCTYPE: <see cref="XDocument.Parse(string)"/> prohibits DTD
    /// processing (the XXE defense), so a legacy declaration-bearing export is refused here.
    /// </remarks>
    private static async Task<Stream> CreateSanitizedSvgStreamAsync(
        Stream stream,
        CancellationToken cancellationToken
    )
    {
        if (stream.CanSeek)
        {
            stream.Position = 0;
        }

        using var reader = new StreamReader(
            stream,
            Encoding.UTF8,
            detectEncodingFromByteOrderMarks: true,
            leaveOpen: true
        );
        var rawSvg = await reader.ReadToEndAsync(cancellationToken);

        string sanitized;
        try
        {
            sanitized = SanitizeSvgContent(rawSvg);
        }
        catch (XmlException ex)
        {
            throw new InvalidOperationException(
                "SVG content could not be parsed as XML and was rejected.",
                ex
            );
        }

        return new MemoryStream(Encoding.UTF8.GetBytes(sanitized));
    }

    /// <summary>
    /// Strips dangerous elements and event-handler attributes from SVG content.
    /// Prevents stored XSS when SVG files are served.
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

        var dangerousElements = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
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

        // Remove dangerous elements (including SMIL animation, external <use>, and <style>)
        doc.Descendants().Where(e => dangerousElements.Contains(e.Name.LocalName)).Remove();

        // Remove event-handler attributes (on*) and obfuscated dangerous URI schemes
        foreach (var el in doc.Descendants())
        {
            var dangerousAttrs = el.Attributes()
                .Where(a =>
                {
                    if (a.Name.LocalName.StartsWith("on", StringComparison.OrdinalIgnoreCase))
                        return true;

                    var normalized = new string(
                        a.Value.Where(c => !char.IsWhiteSpace(c) && !char.IsControl(c)).ToArray()
                    );

                    if (
                        normalized.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase)
                        || normalized.StartsWith("vbscript:", StringComparison.OrdinalIgnoreCase)
                        || normalized.StartsWith("data:", StringComparison.OrdinalIgnoreCase)
                    )
                    {
                        return true;
                    }

                    if (
                        string.Equals(
                            a.Name.LocalName,
                            "attributeName",
                            StringComparison.OrdinalIgnoreCase
                        )
                        && (
                            normalized.StartsWith("on", StringComparison.OrdinalIgnoreCase)
                            || normalized.Contains("href", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(normalized, "src", StringComparison.OrdinalIgnoreCase)
                        )
                    )
                    {
                        return true;
                    }

                    return false;
                })
                .ToList();
            foreach (var attr in dangerousAttrs)
                attr.Remove();
        }

        return doc.ToString();
    }

    // ═══════════════════════════════════════════════════════════════
    // S0.12: Magic-Byte File Validation
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// File signature (magic bytes) for common file types.
    /// Validates that file content matches the declared extension.
    /// </summary>
    private static readonly Dictionary<string, byte[][]> MagicBytes = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        { "jpg", new[] { new byte[] { 0xFF, 0xD8, 0xFF } } },
        { "jpeg", new[] { new byte[] { 0xFF, 0xD8, 0xFF } } },
        { "png", new[] { new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A } } },
        {
            "gif",
            new[]
            {
                new byte[] { 0x47, 0x49, 0x46, 0x38, 0x37, 0x61 },
                new byte[] { 0x47, 0x49, 0x46, 0x38, 0x39, 0x61 },
            }
        },
        { "pdf", new[] { new byte[] { 0x25, 0x50, 0x44, 0x46 } } },
        { "webp", new[] { new byte[] { 0x52, 0x49, 0x46, 0x46 } } },
        { "ico", new[] { new byte[] { 0x00, 0x00, 0x01, 0x00 } } },
        { "webm", new[] { new byte[] { 0x1A, 0x45, 0xDF, 0xA3 } } },
        { "ogg", new[] { new byte[] { 0x4F, 0x67, 0x67, 0x53 } } },
        { "docx", new[] { new byte[] { 0x50, 0x4B, 0x03, 0x04 } } },
        { "xlsx", new[] { new byte[] { 0x50, 0x4B, 0x03, 0x04 } } },
        { "pptx", new[] { new byte[] { 0x50, 0x4B, 0x03, 0x04 } } },
        { "doc", new[] { new byte[] { 0xD0, 0xCF, 0x11, 0xE0 } } },
        { "xls", new[] { new byte[] { 0xD0, 0xCF, 0x11, 0xE0 } } },
    };

    /// <summary>
    /// Validates that the file's actual bytes match the declared extension.
    /// Returns true if extension has no known signature or if bytes match.
    /// </summary>
    private static bool ValidateMagicBytes(Stream stream, string extension)
    {
        if (!MagicBytes.TryGetValue(extension, out var signatures))
            return true; // Unknown extension — skip validation (SVG, DOC, etc. are text-based)

        var maxLen = signatures.Max(s => s.Length);
        var header = new byte[maxLen];
        var bytesRead = stream.Read(header, 0, maxLen);

        return signatures.Any(sig =>
            bytesRead >= sig.Length && sig.SequenceEqual(header.Take(sig.Length))
        );
    }
}
