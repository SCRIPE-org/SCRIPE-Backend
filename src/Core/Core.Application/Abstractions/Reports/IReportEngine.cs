using Core.Domain.Entities.Reports;
using Core.Domain.Enums;

namespace Core.Application.Abstractions.Reports;

/// <summary>
/// The report engine — executes report definitions, exports results, discovers data sources.
/// </summary>
public interface IReportEngine
{
    /// <summary>Execute a report definition and return results as JSON.</summary>
    Task<ReportExecutionResult> ExecuteAsync(string definitionJson, Guid? tenantId = null, CancellationToken ct = default);

    /// <summary>Export report results to a specific format.</summary>
    Task<ReportExportResult> ExportAsync(string definitionJson, ReportOutputFormat format, Guid? tenantId = null, CancellationToken ct = default);

    /// <summary>Get all available data sources (entity types that can be queried).</summary>
    IReadOnlyList<DataSourceInfo> GetDataSources();

    /// <summary>Get queryable fields for a specific data source.</summary>
    IReadOnlyList<DataSourceField> GetFields(string dataSource);

    /// <summary>Validate a report definition for correctness.</summary>
    Task<ReportValidationResult> ValidateAsync(string definitionJson, CancellationToken ct = default);
}

/// <summary>Result of report execution.</summary>
public record ReportExecutionResult
{
    public bool Success { get; init; }
    public string DataJson { get; init; } = "[]";
    public int RowCount { get; init; }
    public int DurationMs { get; init; }
    public string? ErrorMessage { get; init; }
}

/// <summary>Result of report export.</summary>
public record ReportExportResult
{
    public bool Success { get; init; }
    public byte[]? FileContent { get; init; }
    public string FileName { get; init; } = string.Empty;
    public string ContentType { get; init; } = "application/octet-stream";
    public string? ErrorMessage { get; init; }
}

/// <summary>Available data source for reports.</summary>
public record DataSourceInfo
{
    public string Name { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string Module { get; init; } = string.Empty;
    public int FieldCount { get; init; }
}

/// <summary>Queryable field within a data source.</summary>
public record DataSourceField
{
    public string Name { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string DataType { get; init; } = "string";
    public bool IsFilterable { get; init; } = true;
    public bool IsSortable { get; init; } = true;
    public bool IsGroupable { get; init; } = true;
    public IReadOnlyList<AggregateFunction> SupportedAggregations { get; init; } = [];
}

/// <summary>Report definition validation result.</summary>
public record ReportValidationResult(bool IsValid, IReadOnlyList<string> Errors);
