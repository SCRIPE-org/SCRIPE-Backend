using System.Text.RegularExpressions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Infrastructure.Settings;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.Services;

/// <summary>
/// File service implementation for local and cloud file storage.
/// </summary>
public sealed partial class FileService : IFileService
{
    private const long MaxLoadedFileBytes = 10 * 1024 * 1024; // 10 MB cap for in-memory LoadFileAsync

    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<FileService> _logger;
    private readonly Dictionary<string, FileSettings> _schemeSettings;
    private readonly IBlobStorage _blobStorage;
    private readonly BlobStorageSettings _blobStorageSettings;

    public FileService(
        IWebHostEnvironment environment,
        IOptionsMonitor<FileSettings> imageSettings,
        ILogger<FileService> logger,
        IConfiguration configuration,
        IBlobStorage blobStorage,
        IOptions<BlobStorageSettings> blobStorageSettings
    )
    {
        _environment = environment;
        _logger = logger;
        _blobStorage = blobStorage;
        _blobStorageSettings = blobStorageSettings.Value;

        var profileSettings = configuration.GetSection("ProfileImageSettings").Get<FileSettings>()
            ?? configuration.GetSection("AdminImageSettings").Get<FileSettings>()
            ?? new FileSettings
            {
                StoragePath = "FileHost/profile-images",
                RequestPath = "/api/files/profile-images",
                AllowedExtensions = ["jpg", "jpeg", "png", "webp", "gif"],
                MaxFileSizeMb = 3,
            };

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

        _schemeSettings = new Dictionary<string, FileSettings>(StringComparer.OrdinalIgnoreCase)
        {
            ["image"] = new FileSettings
            {
                StoragePath = "FileHost/images",
                RequestPath = "/api/files/images",
                AllowedExtensions = ["jpg", "jpeg", "png", "gif", "webp"],
                MaxFileSizeMb = 10,
            },
            ["tenant-logo"] = configuration.GetSection("TenantLogoSettings").Get<FileSettings>()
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
                MaxFileSizeMb = 10240,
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
            ["hrms-candidate-doc"] = new FileSettings
            {
                StoragePath = "FileHost/hrms-candidate-docs",
                RequestPath = "/api/files/hrms-candidate-docs",
                AllowedExtensions = ["pdf", "doc", "docx", "png", "jpg", "jpeg", "txt"],
                MaxFileSizeMb = 10,
            },
            ["finance-expense-doc"] = new FileSettings
            {
                StoragePath = "FileHost/finance-expense-docs",
                RequestPath = "/api/files/finance-expense-docs",
                AllowedExtensions =
                [
                    "pdf",
                    "doc",
                    "docx",
                    "xls",
                    "xlsx",
                    "png",
                    "jpg",
                    "jpeg",
                    "webp",
                    "txt",
                ],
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

        if (settings.AllowedExtensions != null && !settings.AllowedExtensions.Contains(extension))
        {
            throw new InvalidOperationException(
                $"File type '{extension}' is not allowed for scheme '{scheme}'"
            );
        }

        if (!string.IsNullOrEmpty(preferredFileName) && !IsSafePreferredFileName(preferredFileName))
        {
            throw new InvalidOperationException("Preferred file name must be a single file name.");
        }

        if (stream.Length > settings.MaxFileSizeBytes)
        {
            throw new InvalidOperationException(
                $"File size exceeds maximum of {settings.MaxFileSizeMb}MB"
            );
        }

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

        var contentStream =
            extension == "svg"
                ? await CreateSanitizedSvgStreamAsync(stream, cancellationToken)
                : stream;

        var uniqueFileName = !string.IsNullOrEmpty(preferredFileName)
            ? preferredFileName
            : $"{Guid.NewGuid():N}.{extension}";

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

            _logger.LogWarning(
                "Scheme '{Scheme}' is private/sensitive. Routing to local disk storage fallback.",
                scheme
            );
        }

        var relativePath = Path.Combine(settings.StoragePath!, uniqueFileName);
        var absolutePath = GetAbsolutePath(relativePath);

        var directory = Path.GetDirectoryName(absolutePath)!;
        Directory.CreateDirectory(directory);

        await using var fileStream = new FileStream(absolutePath, FileMode.Create);
        await contentStream.CopyToAsync(fileStream, cancellationToken);

        _logger.LogInformation("Saved file {FileName} to {Path}", fileName, relativePath);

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
}
