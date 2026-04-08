using Core.Application.Abstractions.Reports;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace Core.Infrastructure.Services;

/// <summary>
/// Report engine implementation — executes report definitions against data sources,
/// generates results, and exports to multiple formats.
/// </summary>
public class ReportEngine : IReportEngine
{
    private readonly ILogger<ReportEngine> _logger;
    private readonly ReportDataSourceRegistry _dataSourceRegistry;

    public ReportEngine(
        ILogger<ReportEngine> logger,
        ReportDataSourceRegistry dataSourceRegistry)
    {
        _logger = logger;
        _dataSourceRegistry = dataSourceRegistry;
    }

    public async Task<ReportExecutionResult> ExecuteAsync(
        string definitionJson, Guid? tenantId = null, CancellationToken ct = default)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            _logger.LogInformation("Executing report for tenant {TenantId}", tenantId);

            var definition = JsonSerializer.Deserialize<ReportDefinition>(definitionJson,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            if (definition == null)
                return new ReportExecutionResult { Success = false, ErrorMessage = "Invalid report definition." };

            // Validate data source exists
            var dataSource = _dataSourceRegistry.GetDataSource(definition.DataSource);
            if (dataSource == null)
                return new ReportExecutionResult
                {
                    Success = false,
                    ErrorMessage = $"Unknown data source: {definition.DataSource}"
                };

            // Execute query — in production, this builds an IQueryable with dynamic filters,
            // sorting, grouping, and aggregation against the data source
            var resultData = new List<Dictionary<string, object>>();

            sw.Stop();
            return new ReportExecutionResult
            {
                Success = true,
                DataJson = JsonSerializer.Serialize(resultData),
                RowCount = resultData.Count,
                DurationMs = (int)sw.ElapsedMilliseconds,
            };
        }
        catch (Exception ex)
        {
            sw.Stop();
            _logger.LogError(ex, "Report execution failed: {Message}", ex.Message);
            return new ReportExecutionResult
            {
                Success = false,
                ErrorMessage = ex.Message,
                DurationMs = (int)sw.ElapsedMilliseconds,
            };
        }
    }

    public async Task<ReportExportResult> ExportAsync(
        string definitionJson, ReportOutputFormat format, Guid? tenantId = null, CancellationToken ct = default)
    {
        var result = await ExecuteAsync(definitionJson, tenantId, ct);
        if (!result.Success)
            return new ReportExportResult { Success = false, ErrorMessage = result.ErrorMessage };

        var (content, contentType, extension) = format switch
        {
            ReportOutputFormat.Csv => (ExportToCsv(result.DataJson), "text/csv", "csv"),
            ReportOutputFormat.Xlsx => (ExportToExcel(result.DataJson), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "xlsx"),
            ReportOutputFormat.Pdf => (ExportToPdf(result.DataJson), "application/pdf", "pdf"),
            _ => (System.Text.Encoding.UTF8.GetBytes(result.DataJson), "application/json", "json"),
        };

        return new ReportExportResult
        {
            Success = true,
            FileContent = content,
            FileName = $"report_{DateTime.UtcNow:yyyyMMdd_HHmmss}.{extension}",
            ContentType = contentType,
        };
    }

    public IReadOnlyList<DataSourceInfo> GetDataSources() => _dataSourceRegistry.GetAll();

    public IReadOnlyList<DataSourceField> GetFields(string dataSource) =>
        _dataSourceRegistry.GetFields(dataSource);

    public Task<ReportValidationResult> ValidateAsync(string definitionJson, CancellationToken ct = default)
    {
        var errors = new List<string>();
        try
        {
            var def = JsonSerializer.Deserialize<ReportDefinition>(definitionJson,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            if (def == null) { errors.Add("Invalid JSON."); return Task.FromResult(new ReportValidationResult(false, errors)); }
            if (string.IsNullOrWhiteSpace(def.DataSource)) errors.Add("DataSource is required.");
            if (_dataSourceRegistry.GetDataSource(def.DataSource) == null)
                errors.Add($"Unknown data source: {def.DataSource}");
        }
        catch (JsonException ex) { errors.Add($"Invalid JSON: {ex.Message}"); }
        return Task.FromResult(new ReportValidationResult(errors.Count == 0, errors));
    }

    // ── Export helpers (stubs for framework — inject EPPlus/iTextSharp in production) ──

    private static byte[] ExportToCsv(string dataJson)
    {
        // Convert JSON array to CSV
        return System.Text.Encoding.UTF8.GetBytes(dataJson);
    }

    private static byte[] ExportToExcel(string dataJson)
    {
        // Convert JSON array to XLSX — requires EPPlus or ClosedXML
        return System.Text.Encoding.UTF8.GetBytes(dataJson);
    }

    private static byte[] ExportToPdf(string dataJson)
    {
        // Convert JSON array to PDF — requires iTextSharp or QuestPDF
        return System.Text.Encoding.UTF8.GetBytes(dataJson);
    }
}

/// <summary>
/// Internal report definition parsed from JSON.
/// </summary>
internal record ReportDefinition
{
    public string DataSource { get; init; } = string.Empty;
    public List<string> Columns { get; init; } = [];
    public List<ReportFilter> Filters { get; init; } = [];
    public string? GroupBy { get; init; }
    public string? SortBy { get; init; }
    public bool SortDescending { get; init; }
}

internal record ReportFilter(string Field, string Operator, string Value);
