using System.Buffers;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using Amazon.Runtime;
using Azure;
using Core.Application.DataExchange;
using CsvHelper;
using DocumentFormat.OpenXml.Packaging;
using Ganss.Xss;
using Minio.Exceptions;

namespace Core.Infrastructure.DataExchange;

/// <summary>
/// OWASP-hardened upload inspector enforcing byte-level magic signatures, ZIP-bomb bounds,
/// XXE prohibition (DtdProcessing.Prohibit), external relationship/macro rejection, and HTML sanitization.
/// </summary>
public sealed partial class OwaspSpreadsheetSecurityValidator
{
    public const long MaxUploadBytes = 25L * 1024 * 1024; // 25 MB
    public const long MaxUncompressedBytes = 100L * 1024 * 1024; // 100 MB
    public const int MaxZipEntries = 1_000;
    public const double MaxCompressionRatio = 100.0;

    private const string LegacyXlsUnsupportedMessage =
        "Legacy .xls binary format is not supported; save as .xlsx or UTF-8 .csv.";

    private static readonly HtmlSanitizer CellHtmlSanitizer = CreateCellSanitizer();

    [GeneratedRegex(
        @"(?i)(?:j\s*a\s*v\s*a\s*s\s*c\s*r\s*i\s*p\s*t|v\s*b\s*s\s*c\s*r\s*i\s*p\s*t|d\s*a\s*t\s*a\s*:\s*t\s*e\s*x\s*t\s*/\s*h\s*t\s*m\s*l)\s*:",
        RegexOptions.Compiled
    )]
    private static partial Regex DangerousUriSchemeRegex();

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
            ".xls" => throw new SpreadsheetValidationException(LegacyXlsUnsupportedMessage),
            _ => throw new SpreadsheetValidationException(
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
            return StripDangerousUriSchemes(bidiStripped);

        var hadEntityLikeEscape =
            bidiStripped.Contains("&lt;", StringComparison.OrdinalIgnoreCase)
            || bidiStripped.Contains("&#", StringComparison.Ordinal);

        // Strip markup/script fragments because InputSanitizationMiddleware skips multipart/form-data
        var sanitized = CellHtmlSanitizer.Sanitize(bidiStripped);

        // Preserve plain text punctuation (<, >, &, ") without HTML-entity corruption in spreadsheets/DB
        if (!hadEntityLikeEscape)
        {
            sanitized = WebUtility.HtmlDecode(sanitized);
        }
        else
        {
            sanitized = sanitized.Replace("&amp;", "&", StringComparison.Ordinal);
        }

        return StripDangerousUriSchemes(sanitized);
    }

    private static string StripDangerousUriSchemes(string text)
    {
        if (string.IsNullOrEmpty(text))
            return text;

        return text.Contains(':') ? DangerousUriSchemeRegex().Replace(text, string.Empty) : text;
    }

    public async Task<SpreadsheetFormat> ValidateStreamAsync(
        Stream stream,
        string fileName,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (string.IsNullOrWhiteSpace(fileName))
            throw new SpreadsheetValidationException("File name is required.");

        var format = DetectFormatFromExtension(fileName);

        if (!stream.CanSeek)
            throw new SpreadsheetValidationException(
                "Upload stream must be seekable for OWASP inspection."
            );

        var length = stream.Length;
        if (length <= 0)
            throw new SpreadsheetValidationException("Uploaded file is empty.");
        if (length > MaxUploadBytes)
            throw new SpreadsheetValidationException(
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
        if (IsLegacyOle2Magic(header, read))
            throw new SpreadsheetValidationException(LegacyXlsUnsupportedMessage);

        // PK ZIP local file header: 50 4B 03 04 (empty/spanned signatures rejected for upload)
        if (
            read < 4
            || header[0] != 0x50
            || header[1] != 0x4B
            || header[2] != 0x03
            || header[3] != 0x04
        )
        {
            throw new SpreadsheetValidationException(
                "Invalid .xlsx signature. The file is not a valid OpenXML workbook archive."
            );
        }

        stream.Position = 0;
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);

        if (archive.Entries.Count == 0 || archive.Entries.Count > MaxZipEntries)
        {
            throw new SpreadsheetValidationException(
                $"Invalid archive entry count ({archive.Entries.Count}). Maximum allowed is {MaxZipEntries}."
            );
        }

        var hasContentTypes = false;
        long totalUncompressed = 0;
        var drainBuffer = ArrayPool<byte>.Shared.Rent(16 * 1024);

        try
        {
            foreach (var entry in archive.Entries)
            {
                ct.ThrowIfCancellationRequested();

                var normalizedName = entry.FullName.Replace('\\', '/').TrimStart('/');
                if (
                    normalizedName.Equals("[Content_Types].xml", StringComparison.OrdinalIgnoreCase)
                )
                    hasContentTypes = true;

                if (
                    normalizedName.EndsWith("vbaProject.bin", StringComparison.OrdinalIgnoreCase)
                    || normalizedName.EndsWith(".xlsm", StringComparison.OrdinalIgnoreCase)
                    || normalizedName.StartsWith(
                        "xl/macrosheets/",
                        StringComparison.OrdinalIgnoreCase
                    )
                    || normalizedName.StartsWith(
                        "xl/intlMacrosheets/",
                        StringComparison.OrdinalIgnoreCase
                    )
                    || normalizedName.StartsWith(
                        "xl/dialogsheets/",
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    throw new SpreadsheetValidationException(
                        "Macro-enabled workbooks or embedded VBA payloads are prohibited by security policy."
                    );
                }

                if (
                    normalizedName.EndsWith(".bin", StringComparison.OrdinalIgnoreCase)
                    || normalizedName.StartsWith("xl/activeX/", StringComparison.OrdinalIgnoreCase)
                    || normalizedName.StartsWith(
                        "xl/embeddings/",
                        StringComparison.OrdinalIgnoreCase
                    )
                    || normalizedName.StartsWith(
                        "xl/externalLinks/",
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    throw new SpreadsheetValidationException(
                        $"Prohibited OpenXML component '{normalizedName}' rejected by security policy."
                    );
                }

                if (entry.Length < 0)
                    throw new SpreadsheetValidationException(
                        "Corrupted archive entry size detected."
                    );

                var remainingBudget = MaxUncompressedBytes - totalUncompressed;
                if (remainingBudget < 0)
                {
                    throw new SpreadsheetValidationException(
                        "Archive uncompressed payload exceeds the 100 MB safety ceiling."
                    );
                }

                await using var entryStream = entry.Open();
                await using var boundedStream = new BoundedZipEntryStream(
                    entryStream,
                    entry.CompressedLength,
                    () => totalUncompressed,
                    delta =>
                    {
                        totalUncompressed += delta;
                        if (totalUncompressed > MaxUncompressedBytes)
                        {
                            throw new SpreadsheetValidationException(
                                "Archive uncompressed payload exceeds the 100 MB safety ceiling."
                            );
                        }
                    }
                );

                if (
                    normalizedName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)
                    || normalizedName.EndsWith(".rels", StringComparison.OrdinalIgnoreCase)
                )
                {
                    var checkRelationships = normalizedName.EndsWith(
                        ".rels",
                        StringComparison.OrdinalIgnoreCase
                    );
                    await ValidateXmlSafetyAsync(boundedStream, checkRelationships, ct);
                }
                else
                {
                    while (await boundedStream.ReadAsync(drainBuffer, ct) > 0)
                    {
                        ct.ThrowIfCancellationRequested();
                    }
                }
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(drainBuffer);
        }

        if (!hasContentTypes)
        {
            throw new SpreadsheetValidationException(
                "Invalid OpenXML archive: missing [Content_Types].xml descriptor."
            );
        }

        if (
            compressedTotalBytes > 0
            && totalUncompressed > 5_242_880
            && totalUncompressed / (double)compressedTotalBytes > MaxCompressionRatio
        )
        {
            throw new SpreadsheetValidationException(
                "Archive overall compression ratio exceeds safety limits."
            );
        }
    }

    private static async Task ValidateXmlSafetyAsync(
        Stream entryStream,
        bool checkRelationships,
        CancellationToken ct
    )
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            Async = true,
            MaxCharactersInDocument = 50_000_000,
        };

        using var xmlReader = XmlReader.Create(entryStream, settings);
        while (await xmlReader.ReadAsync())
        {
            ct.ThrowIfCancellationRequested();

            if (
                checkRelationships
                && xmlReader.NodeType == XmlNodeType.Element
                && xmlReader.LocalName.Equals("Relationship", StringComparison.OrdinalIgnoreCase)
            )
            {
                var targetMode = xmlReader.GetAttribute("TargetMode");
                if (string.Equals(targetMode, "External", StringComparison.OrdinalIgnoreCase))
                {
                    throw new SpreadsheetValidationException(
                        "External relationships are prohibited by security policy."
                    );
                }

                var target = xmlReader.GetAttribute("Target");
                if (IsExternalOrUncTarget(target))
                {
                    throw new SpreadsheetValidationException(
                        "External or UNC relationship targets are prohibited by security policy."
                    );
                }
            }
        }
    }

    private static bool IsExternalOrUncTarget(string? target)
    {
        if (string.IsNullOrWhiteSpace(target))
            return false;

        var trimmed = target.Trim();
        return trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("ftp://", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("file://", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("smb://", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("\\\\", StringComparison.Ordinal)
            || trimmed.StartsWith("//", StringComparison.Ordinal);
    }

    private static async Task ValidateDelimitedTextAsync(Stream stream, CancellationToken ct)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(64 * 1024);
        var utf8 = new UTF8Encoding(
            encoderShouldEmitUTF8Identifier: false,
            throwOnInvalidBytes: true
        );
        var decoder = utf8.GetDecoder();
        var charBuffer = ArrayPool<char>.Shared.Rent(utf8.GetMaxCharCount(buffer.Length) + 8);

        try
        {
            var isFirstChunk = true;
            var totalBytes = 0L;

            while (true)
            {
                ct.ThrowIfCancellationRequested();
                var bytesRead = await stream.ReadAsync(buffer, ct);
                if (bytesRead == 0)
                    break;

                totalBytes += bytesRead;

                if (isFirstChunk)
                {
                    isFirstChunk = false;
                    if (IsLegacyOle2Magic(buffer, bytesRead))
                        throw new SpreadsheetValidationException(LegacyXlsUnsupportedMessage);

                    // Reject ZIP / PNG / PDF / ELF / PE binary masquerading as .csv/.tsv
                    if (
                        (bytesRead >= 2 && buffer[0] == 0x50 && buffer[1] == 0x4B)
                        || (
                            bytesRead >= 4
                            && buffer[0] == 0x25
                            && buffer[1] == 0x50
                            && buffer[2] == 0x44
                            && buffer[3] == 0x46
                        )
                        || (bytesRead >= 2 && buffer[0] == 0x4D && buffer[1] == 0x5A)
                        || (
                            bytesRead >= 4
                            && buffer[0] == 0x7F
                            && buffer[1] == 0x45
                            && buffer[2] == 0x4C
                            && buffer[3] == 0x46
                        )
                        || (
                            bytesRead >= 4
                            && buffer[0] == 0x89
                            && buffer[1] == 0x50
                            && buffer[2] == 0x4E
                            && buffer[3] == 0x47
                        )
                    )
                    {
                        throw new SpreadsheetValidationException(
                            "Binary file signature detected inside delimited upload."
                        );
                    }
                }

                for (var i = 0; i < bytesRead; i++)
                {
                    if (buffer[i] == 0x00)
                        throw new SpreadsheetValidationException(
                            "Binary NUL byte detected inside CSV/TSV file."
                        );
                }

                decoder.Convert(
                    buffer,
                    0,
                    bytesRead,
                    charBuffer,
                    0,
                    charBuffer.Length,
                    flush: false,
                    out _,
                    out _,
                    out _
                );
            }

            if (totalBytes == 0)
                throw new SpreadsheetValidationException("Delimited text file is empty.");

            // Flush decoder to catch truncated multi-byte UTF-8 sequences at EOF
            decoder.Convert(
                [],
                0,
                0,
                charBuffer,
                0,
                charBuffer.Length,
                flush: true,
                out _,
                out _,
                out _
            );
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
            ArrayPool<char>.Shared.Return(charBuffer);
        }
    }

    private static bool IsLegacyOle2Magic(byte[] buffer, int length) =>
        length >= 4
        && buffer[0] == 0xD0
        && buffer[1] == 0xCF
        && buffer[2] == 0x11
        && buffer[3] == 0xE0;

    public static bool IsFileParseException(Exception ex)
    {
        for (var current = ex; current is not null; current = current.InnerException)
        {
            if (
                current
                is SpreadsheetValidationException
                    or FormatException
                    or InvalidDataException
                    or XmlException
                    or OpenXmlPackageException
                    or DecoderFallbackException
                    or CsvFormatException
                    or CsvValidationException
                    or OverflowException
            )
            {
                return true;
            }
        }

        return false;
    }

    public static bool IsStorageTransportException(Exception ex)
    {
        if (ex is OperationCanceledException)
            return false;

        for (var current = ex; current is not null; current = current.InnerException)
        {
            if (
                (current is IOException && current is not InvalidDataException)
                || current
                    is HttpRequestException
                        or SocketException
                        or TimeoutException
                        or AuthenticationException
                        or AmazonServiceException
                        or AmazonClientException
                        or RequestFailedException
                        or MinioException
            )
            {
                return true;
            }
        }

        return false;
    }

    private sealed class BoundedZipEntryStream(
        Stream inner,
        long compressedLength,
        Func<long> getTotalUncompressed,
        Action<long> addActualBytes
    ) : Stream
    {
        private long _entryBytesRead;

        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => _entryBytesRead;
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var read = inner.Read(buffer, offset, count);
            AccountBytes(read);
            return read;
        }

        public override async ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default
        )
        {
            var read = await inner.ReadAsync(buffer, cancellationToken);
            AccountBytes(read);
            return read;
        }

        public override async Task<int> ReadAsync(
            byte[] buffer,
            int offset,
            int count,
            CancellationToken cancellationToken
        )
        {
            var read = await inner.ReadAsync(buffer.AsMemory(offset, count), cancellationToken);
            AccountBytes(read);
            return read;
        }

        private void AccountBytes(int read)
        {
            if (read <= 0)
                return;

            _entryBytesRead += read;
            addActualBytes(read);

            if (
                compressedLength > 0
                && _entryBytesRead > 1_048_576
                && (double)_entryBytesRead / compressedLength > MaxCompressionRatio
            )
            {
                throw new SpreadsheetValidationException(
                    "Archive entry exceeds the maximum permitted compression ratio."
                );
            }

            if (getTotalUncompressed() > MaxUncompressedBytes)
            {
                throw new SpreadsheetValidationException(
                    "Archive uncompressed payload exceeds the 100 MB safety ceiling."
                );
            }
        }

        public override void Flush() { }

        public override long Seek(long offset, SeekOrigin origin) =>
            throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) =>
            throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                inner.Dispose();
            base.Dispose(disposing);
        }

        public override async ValueTask DisposeAsync()
        {
            await inner.DisposeAsync();
            await base.DisposeAsync();
        }
    }
}
