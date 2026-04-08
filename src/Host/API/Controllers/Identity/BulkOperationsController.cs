using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Domain.Enums;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Bulk Operations controller — async import/export with progress tracking.
///
/// Permissions:
/// - bulk_operations.view — view operation history
/// - bulk_operations.import — start imports
/// - bulk_operations.export — start exports
/// - bulk_operations.cancel — cancel running operations
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/bulk-operations")]
[AdminOnly]
[BelongsToModule("Identity")]
public class BulkOperationsController : ControllerBase
{
    private readonly IBulkOperationService _bulkService;

    public BulkOperationsController(IBulkOperationService bulkService)
    {
        _bulkService = bulkService;
    }

    /// <summary>
    /// List bulk operations (filterable by tenant and status).
    /// </summary>
    [HttpGet]
    [PermissionRequired("bulk_operations.view")]
    public async Task<IActionResult> List(
        [FromQuery] Guid? tenantId,
        [FromQuery] BulkOperationStatus? status,
        CancellationToken ct)
    {
        var operations = await _bulkService.ListAsync(tenantId, status, ct);
        return Ok(operations.Select(o => new
        {
            o.Id,
            o.OperationType,
            o.EntityType,
            o.OriginalFileName,
            o.Status,
            o.TotalRows,
            o.ProcessedRows,
            o.FailedRows,
            o.SkippedRows,
            Progress = o.TotalRows > 0 ? (double)o.ProcessedRows / o.TotalRows * 100 : 0,
            o.StartedAt,
            o.CompletedAt,
        }));
    }

    /// <summary>
    /// Get progress for a specific operation.
    /// </summary>
    [HttpGet("{id:guid}")]
    [PermissionRequired("bulk_operations.view")]
    public async Task<IActionResult> GetProgress(Guid id, CancellationToken ct)
    {
        var operation = await _bulkService.GetProgressAsync(id, ct);
        if (operation == null) return NotFound();
        return Ok(operation);
    }

    /// <summary>
    /// Start a bulk import from an uploaded file.
    /// </summary>
    [HttpPost("import")]
    [PermissionRequired("bulk_operations.import")]
    [RequestSizeLimit(50_000_000)] // 50MB max
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> Import(
        [FromForm] BulkImportRequest request,
        CancellationToken ct)
    {
        if (request.File == null || request.File.Length == 0)
            return BadRequest(new { error = "File is empty." });

        using var stream = request.File.OpenReadStream();
        var operation = await _bulkService.StartImportAsync(
            request.EntityType, stream, request.File.FileName, request.TenantId, null, ct);
        return CreatedAtAction(nameof(GetProgress), new { id = operation.Id },
            new { operation.Id, operation.Status, operation.EntityType });
    }

    /// <summary>
    /// Start a bulk export operation.
    /// </summary>
    [HttpPost("export")]
    [PermissionRequired("bulk_operations.export")]
    public async Task<IActionResult> Export([FromBody] BulkExportRequest request, CancellationToken ct)
    {
        var operation = await _bulkService.StartExportAsync(
            request.EntityType, request.FilterJson, request.Format, request.TenantId, null, ct);
        return CreatedAtAction(nameof(GetProgress), new { id = operation.Id },
            new { operation.Id, operation.Status, operation.OriginalFileName });
    }

    /// <summary>
    /// Cancel a running bulk operation.
    /// </summary>
    [HttpPost("{id:guid}/cancel")]
    [PermissionRequired("bulk_operations.cancel")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct)
    {
        await _bulkService.CancelAsync(id, ct);
        return NoContent();
    }
}

/// <summary>
/// Request model for bulk import — wraps file + metadata for Swagger compatibility.
/// </summary>
public class BulkImportRequest
{
    /// <summary>Entity type to import (e.g., "Admin", "Tenant").</summary>
    public string EntityType { get; set; } = string.Empty;

    /// <summary>The CSV/Excel file to import.</summary>
    public IFormFile File { get; set; } = default!;

    /// <summary>Optional tenant scope for the import.</summary>
    public Guid? TenantId { get; set; }
}

public record BulkExportRequest(
    string EntityType,
    string? FilterJson = null,
    string Format = "csv",
    Guid? TenantId = null);
