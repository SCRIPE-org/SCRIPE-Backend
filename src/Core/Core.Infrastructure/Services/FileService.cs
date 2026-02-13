using Core.Application.Abstractions;
using Core.Infrastructure.Settings;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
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

    public FileService(
        IWebHostEnvironment environment,
        IOptionsMonitor<FileSettings> imageSettings,
        ILogger<FileService> logger,
        Microsoft.Extensions.Configuration.IConfiguration configuration
    )
    {
        _environment = environment;
        _logger = logger;

        // Default settings - can be extended via DI
        _schemeSettings = new Dictionary<string, FileSettings>
        {
            ["image"] = new FileSettings
            {
                StoragePath = "uploads/images",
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
                    AllowedExtensions = null,
                    MaxFileSizeMb = 10,
                },
            ["admin-image"] =
                configuration.GetSection("AdminImageSettings").Get<FileSettings>()
                ?? new FileSettings
                {
                    StoragePath = "FileHost/admins-images",
                    RequestPath = "/api/files/admin-images",
                    AllowedExtensions = ["jpg", "jpeg", "png", "webp", "gif"],
                    MaxFileSizeMb = 3,
                },
            ["video"] = new FileSettings
            {
                StoragePath = "uploads/videos",
                RequestPath = "/api/files/videos",
                AllowedExtensions = ["mp4", "webm", "mov", "avi"],
                MaxFileSizeMb = 10240, // 10GB
            },
            ["pdf"] = new FileSettings
            {
                StoragePath = "uploads/pdfs",
                RequestPath = "/api/files/pdfs",
                AllowedExtensions = ["pdf"],
                MaxFileSizeMb = 100,
            },
            ["document"] = new FileSettings
            {
                StoragePath = "uploads/documents",
                RequestPath = "/api/files/documents",
                AllowedExtensions = ["pdf", "doc", "docx", "xls", "xlsx", "pptx"],
                MaxFileSizeMb = 100,
            },
        };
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

        // Validate size
        if (stream.Length > settings.MaxFileSizeBytes)
        {
            throw new InvalidOperationException(
                $"File size exceeds maximum of {settings.MaxFileSizeMb}MB"
            );
        }

        // Generate filename
        // If preferredFileName is provided, use it. Otherwise generate unique ID.
        var uniqueFileName = !string.IsNullOrEmpty(preferredFileName)
            ? preferredFileName
            : $"{Guid.NewGuid():N}.{extension}";

        var relativePath = Path.Combine(settings.StoragePath!, uniqueFileName);
        var absolutePath = GetAbsolutePath(relativePath);

        // Ensure directory exists
        var directory = Path.GetDirectoryName(absolutePath)!;
        Directory.CreateDirectory(directory);

        // Save file
        await using var fileStream = new FileStream(absolutePath, FileMode.Create);
        await stream.CopyToAsync(fileStream, cancellationToken);

        _logger.LogInformation("Saved file {FileName} to {Path}", fileName, relativePath);

        // Return URL path
        return $"{settings.RequestPath}/{uniqueFileName}";
    }

    public Task DeleteFileAsync(string filePath, CancellationToken cancellationToken = default)
    {
        var absolutePath = GetAbsolutePath(filePath);

        if (File.Exists(absolutePath))
        {
            File.Delete(absolutePath);
            _logger.LogInformation("Deleted file {Path}", filePath);
        }

        return Task.CompletedTask;
    }

    public Task<bool> FileExistsAsync(
        string filePath,
        CancellationToken cancellationToken = default
    )
    {
        var absolutePath = GetAbsolutePath(filePath);
        return Task.FromResult(File.Exists(absolutePath));
    }

    public string GetAbsolutePath(string relativePath)
    {
        // Remove URL prefix if present
        foreach (var settings in _schemeSettings.Values)
        {
            if (relativePath.StartsWith(settings.RequestPath ?? ""))
            {
                relativePath = relativePath.Replace(settings.RequestPath!, settings.StoragePath!);
                break;
            }
        }

        return Path.Combine(_environment.ContentRootPath, relativePath);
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
}
