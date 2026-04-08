using Asp.Versioning;
using Core.Application.Abstractions.Reports;
using Core.Application.Authorization;
using Core.Domain.Enums;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Reports controller — report builder, execution, and export.
///
/// Permissions:
/// - reports.view — view saved reports and data sources
/// - reports.create — create report definitions
/// - reports.update — update report definitions
/// - reports.delete — delete saved reports
/// - reports.export — export results as PDF/Excel/CSV
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[AdminOnly]
[BelongsToModule("Identity")]
public class ReportsController : ControllerBase
{
    private readonly IReportEngine _engine;

    public ReportsController(IReportEngine engine)
    {
        _engine = engine;
    }

    /// <summary>
    /// Get available data sources for report building.
    /// </summary>
    [HttpGet("data-sources")]
    [PermissionRequired("reports.view")]
    public IActionResult GetDataSources()
    {
        return Ok(_engine.GetDataSources());
    }

    /// <summary>
    /// Get queryable fields for a specific data source.
    /// </summary>
    [HttpGet("data-sources/{name}/fields")]
    [PermissionRequired("reports.view")]
    public IActionResult GetFields(string name)
    {
        var fields = _engine.GetFields(name);
        if (fields.Count == 0) return NotFound($"Data source '{name}' not found.");
        return Ok(fields);
    }

    /// <summary>
    /// Validate a report definition.
    /// </summary>
    [HttpPost("validate")]
    [PermissionRequired("reports.create")]
    public async Task<IActionResult> Validate([FromBody] ReportRequest request, CancellationToken ct)
    {
        var result = await _engine.ValidateAsync(request.DefinitionJson, ct);
        return Ok(result);
    }

    /// <summary>
    /// Execute a report and return JSON results.
    /// </summary>
    [HttpPost("execute")]
    [PermissionRequired("reports.view")]
    public async Task<IActionResult> Execute([FromBody] ReportRequest request, CancellationToken ct)
    {
        var result = await _engine.ExecuteAsync(request.DefinitionJson, request.TenantId, ct);
        return Ok(result);
    }

    /// <summary>
    /// Export report results to a specific format (CSV, Excel, PDF, JSON).
    /// </summary>
    [HttpPost("export")]
    [PermissionRequired("reports.export")]
    public async Task<IActionResult> Export([FromBody] ExportRequest request, CancellationToken ct)
    {
        var result = await _engine.ExportAsync(request.DefinitionJson, request.Format, request.TenantId, ct);
        if (!result.Success)
            return BadRequest(new { error = result.ErrorMessage });

        return File(result.FileContent!, result.ContentType, result.FileName);
    }
}

public record ReportRequest(string DefinitionJson, Guid? TenantId = null);
public record ExportRequest(string DefinitionJson, ReportOutputFormat Format, Guid? TenantId = null);
