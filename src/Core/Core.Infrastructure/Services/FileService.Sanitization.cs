using System.Text;
using System.Xml;
using Core.Application.Common;
using Core.Infrastructure.Settings;

namespace Core.Infrastructure.Services;

/// <summary>
/// Content-type lookup, filename sanitization, scheme resolution, and SVG/magic-byte validation
/// for <see cref="FileService"/>.
/// </summary>
public sealed partial class FileService
{
    /// <inheritdoc />
    public string GetContentType(string extension) =>
        extension.ToLowerInvariant() switch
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

    /// <inheritdoc />
    public string SanitizeFileName(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            return "file";

        var result = fileName.Replace(' ', '-');
        var invalidChars = Path.GetInvalidFileNameChars().Concat(['/', '\\', ':']).Distinct();
        foreach (var c in invalidChars)
            result = result.Replace(c, '-');

        while (result.Contains("--"))
            result = result.Replace("--", "-");

        result = result.Trim('-');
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
            return settings;

        throw new InvalidOperationException(
            $"Unknown file scheme '{scheme}'. Allowed schemes: {string.Join(", ", _schemeSettings.Keys)}"
        );
    }

    private static async Task<Stream> CreateSanitizedSvgStreamAsync(
        Stream stream,
        CancellationToken cancellationToken
    )
    {
        if (stream.CanSeek)
            stream.Position = 0;

        using var reader = new StreamReader(
            stream,
            Encoding.UTF8,
            detectEncodingFromByteOrderMarks: true,
            leaveOpen: true
        );
        var rawSvg = await reader.ReadToEndAsync(cancellationToken);

        try
        {
            var sanitized = SanitizeSvgContent(rawSvg);
            return new MemoryStream(Encoding.UTF8.GetBytes(sanitized));
        }
        catch (XmlException ex)
        {
            throw new InvalidOperationException(
                "SVG content could not be parsed as XML and was rejected.",
                ex
            );
        }
    }

    public static string SanitizeSvgContent(string svgContent) =>
        Core.Application.Security.MediaUploadSecurityPolicy.SanitizeSvgContent(svgContent);

    private static bool ValidateMagicBytes(Stream stream, string extension) =>
        Core.Application.Security.MediaUploadSecurityPolicy.ValidateMagicBytes(stream, extension);
}
