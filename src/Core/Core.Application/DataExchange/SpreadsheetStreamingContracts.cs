namespace Core.Application.DataExchange;

public enum SpreadsheetFormat
{
    Xlsx = 1,
    Csv = 2,
    Tsv = 3,
}

public sealed record SpreadsheetSheetMetadata(
    string SheetName,
    IReadOnlyList<string> Headers,
    IReadOnlyList<IReadOnlyDictionary<string, string?>> SampleRows,
    int EstimatedRowCount,
    bool IsEmpty
);

public sealed record SpreadsheetInspectResult(
    SpreadsheetFormat Format,
    string FileName,
    long ByteSize,
    IReadOnlyList<SpreadsheetSheetMetadata> Sheets,
    IReadOnlyDictionary<string, string>? TemplateSchemaFingerprints = null
);

public sealed record SpreadsheetRow(
    string SheetName,
    int RowNumber,
    IReadOnlyDictionary<string, string?> Cells
);

public sealed record MultiTabTemplateSheetSpec(
    string SheetName,
    string EntityKey,
    DataExchangeEntityDescriptor Descriptor,
    string? SchemaFingerprint = null
);

public sealed record RejectedWorkbookRow(
    int OriginalRowNumber,
    string ErrorCode,
    string ErrorColumn,
    string ErrorMessage,
    string? CascadeParentRef,
    IReadOnlyDictionary<string, string?> OriginalCells
);

public sealed record RejectedWorkbookSheetSpec(
    string SheetName,
    string EntityKey,
    IReadOnlyList<string> Headers,
    IReadOnlyList<RejectedWorkbookRow> Rows
);

/// <summary>
/// Forward-only streaming reader/writer and template builder for .xlsx, .csv, and .tsv workbooks
/// with OWASP upload hardening, CSV formula neutralization, UTF-8 BOM, and @ Text formatting.
/// </summary>
public interface ISpreadsheetStreamEngine
{
    Task<SpreadsheetInspectResult> ValidateAndInspectAsync(
        Stream stream,
        string fileName,
        CancellationToken ct = default
    );

    IAsyncEnumerable<SpreadsheetRow> ReadRowsAsync(
        Stream stream,
        string fileName,
        string? sheetName,
        CancellationToken ct = default
    );

    Task WriteDataWorkbookAsync(
        Stream output,
        SpreadsheetFormat format,
        string sheetName,
        IReadOnlyList<DataExchangeColumnDescriptor> columns,
        IAsyncEnumerable<IReadOnlyDictionary<string, string?>> rows,
        bool includeArabicHeaders,
        CancellationToken ct = default
    );

    Task WriteMultiTabTemplateAsync(
        Stream output,
        SpreadsheetFormat format,
        IReadOnlyList<MultiTabTemplateSheetSpec> sheets,
        string locale = "en",
        CancellationToken ct = default
    );

    Task WriteRejectedWorkbookAsync(
        Stream output,
        IReadOnlyList<RejectedWorkbookSheetSpec> sheets,
        CancellationToken ct = default
    );
}
