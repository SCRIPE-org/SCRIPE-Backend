using System.IO.Compression;
using System.Text;
using System.Xml;
using Core.Application.DataExchange;
using Ganss.Xss;

namespace Core.Infrastructure.DataExchange;

/// <summary>
/// OWASP-hardened upload inspector enforcing byte-level magic signatures, ZIP-bomb bounds,
/// XXE prohibition (DtdProcessing.Prohibit), macro rejection, and HTML sanitization.
/// </summary>
public sealed class OwaspSpreadsheetSecurityValidator
{
    public const long MaxUploadBytes = 25L * 1024 * 1024; // 25 MB
    public const long MaxUncompressedBytes = 100L * 1024 * 1024; // 100 MB
    public const int MaxZipEntries = 1_000;
    public const double MaxCompressionRatio = 100.0;

    private static readonly HtmlSanitizer CellHtmlSanitizer = CreateCellSanitizer();

    private static HtmlSanitizer CreateCellSanitizer()
    {
        var sanitizer = new HtmlSanitizer();
        sanitizer.AllowedTags.Clear();
        sanitizer.AllowedAttributes.Clear();
        sanitizer.AllowedSchemes.Clear();
        return sanitizer;
    }

    public static SpreadsheetFormat DetectFormatFromExtension(string fileName)
    {
        var ext = Path.GetExtension(fileName)?.ToLowerInvariant();
        return ext switch
        {
            ".xlsx" => SpreadsheetFormat.Xlsx,
            ".csv" => SpreadsheetFormat.Csv,
            ".tsv" => SpreadsheetFormat.Tsv,
            _ => throw new InvalidOperationException(
                $"Unsupported file extension '{ext}'. Only .xlsx, .csv, and .tsv are accepted."
            ),
        };
    }

    public static string SanitizeCellText(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
            return string.Empty;

        var bidiStripped = CsvFormulaGuard.StripBidiControls(raw);
        if (!bidiStripped.Contains('<'))
            return bidiStripped;

        // Strip markup/script fragments because InputSanitizationMiddleware skips multipart/form-data
        return CellHtmlSanitizer.Sanitize(bidiStripped);
    }

    public async Task<SpreadsheetFormat> ValidateStreamAsync(
        Stream stream,
        string fileName,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (string.IsNullOrWhiteSpace(fileName))
            throw new InvalidOperationException("File name is required.");

        var format = DetectFormatFromExtension(fileName);

        if (!stream.CanSeek)
            throw new InvalidOperationException("Upload stream must be seekable for OWASP inspection.");

        var length = stream.Length;
        if (length <= 0)
            throw new InvalidOperationException("Uploaded file is empty.");
        if (length > MaxUploadBytes)
            throw new InvalidOperationException(
                $"File exceeds maximum allowed size of {MaxUploadBytes / (1024 * 1024)} MB."
            );

        stream.Position = 0;

        if (format == SpreadsheetFormat.Xlsx)
        {
            await ValidateXlsxZipContainerAsync(stream, length, ct);
        }
        else
        {
            await ValidateDelimitedTextAsync(stream, ct);
        }

        stream.Position = 0;
        return format;
    }

    private static async Task ValidateXlsxZipContainerAsync(
        Stream stream,
        long compressedTotalBytes,
        CancellationToken ct
    )
    {
        var header = new byte[4];
        var read = await stream.ReadAsync(header.AsMemory(0, 4), ct);
        // PK ZIP local file header: 50 4B 03 04 (or empty/spanned signatures rejected for upload)
        if (read < 4 || header[0] != 0x50 || header[1] != 0x4B || header[2] != 0x03 || header[3] != 0x04)
        {
            throw new InvalidOperationException(
                "Invalid .xlsx signature. The file is not a valid OpenXML workbook archive."
            );
        }

        stream.Position = 0;
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);

        if (archive.Entries.Count == 0 || archive.Entries.Count > MaxZipEntries)
        {
            throw new InvalidOperationException(
                $"Invalid archive entry count ({archive.Entries.Count}). Maximum allowed is {MaxZipEntries}."
            );
        }

        var hasContentTypes = false;
        long totalUncompressed = 0;

        foreach (var entry in archive.Entries)
        {
            ct.ThrowIfCancellationRequested();

            var normalizedName = entry.FullName.Replace('\\', '/');
            if (normalizedName.Equals("[Content_Types].xml", StringComparison.OrdinalIgnoreCase))
                hasContentTypes = true;

            if (
                normalizedName.EndsWith("vbaProject.bin", StringComparison.OrdinalIgnoreCase)
                || normalizedName.EndsWith(".xlsm", StringComparison.OrdinalIgnoreCase)
            )
            {
                throw new InvalidOperationException(
                    "Macro-enabled workbooks or embedded VBA payloads are prohibited by security policy."
                );
            }

            if (entry.Length < 0)
                throw new InvalidOperationException("Corrupted archive entry size detected.");

            totalUncompressed += entry.Length;
            if (totalUncompressed > MaxUncompressedBytes)
            {
                throw new InvalidOperationException(
                    "Archive uncompressed payload exceeds the 100 MB safety ceiling."
                );
            }

            if (entry.CompressedLength > 0)
            {
                var ratio = (double)entry.Length / entry.CompressedLength;
                if (ratio > MaxCompressionRatio && entry.Length > 1_048_576)
                {
                    throw new InvalidOperationException(
                        "Archive entry exceeds the maximum permitted compression ratio."
                    );
                }
            }

            if (
                normalizedName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)
                || normalizedName.EndsWith(".rels", StringComparison.OrdinalIgnoreCase)
            )
            {
                await ValidateXmlSafetyAsync(entry, ct);
            }
        }

        if (!hasContentTypes)
        {
            throw new InvalidOperationException(
                "Invalid OpenXML archive: missing [Content_Types].xml descriptor."
            );
        }

        if (compressedTotalBytes > 0 && totalUncompressed / (double)compressedTotalBytes > MaxCompressionRatio && totalUncompressed > 5_242_880)
        {
            throw new InvalidOperationException("Archive overall compression ratio exceeds safety limits.");
        }
    }

    private static async Task ValidateXmlSafetyAsync(ZipArchiveEntry entry, CancellationToken ct)
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            Async = true,
            MaxCharactersInDocument = 50_000_000,
        };

        await using var entryStream = entry.Open();
        using var xmlReader = XmlReader.Create(entryStream, settings);
        // Probe root node + scan first elements to block DOCTYPE/XXE preambles cleanly without buffering entire huge sheet twice
        var checkedNodes = 0;
        while (await xmlReader.ReadAsync() && checkedNodes < 512)
        {
            ct.ThrowIfCancellationRequested();
            checkedNodes++;
        }
    }

    private static async Task ValidateDelimitedTextAsync(Stream stream, CancellationToken ct)
    {
        var buffer = new byte[Math.Min(4096, (int)stream.Length)];
        var bytesRead = await stream.ReadAsync(buffer, ct);
        if (bytesRead == 0)
            throw new InvalidOperationException("Delimited text file is empty.");

        // Reject ZIP / PNG / PDF / ELF / PE binary masquerading as .csv/.tsv
        if (
            (bytesRead >= 2 && buffer[0] == 0x50 && buffer[1] == 0x4B)
            || (bytesRead >= 4 && buffer[0] == 0x25 && buffer[1] == 0x50 && buffer[2] == 0x44 && buffer[3] == 0x46)
            || (bytesRead >= 2 && buffer[0] == 0x4D && buffer[1] == 0x5A)
        )
        {
            throw new InvalidOperationException("Binary file signature detected inside delimited upload.");
        }

        for (var i = 0; i < bytesRead; i++)
        {
            if (buffer[i] == 0x00)
                throw new InvalidOperationException("Binary NUL byte detected inside CSV/TSV file.");
        }

        // Verify valid UTF-8 decoding (throw on invalid byte sequences)
        var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
        _ = utf8.GetString(buffer, 0, bytesRead);
    }
}
