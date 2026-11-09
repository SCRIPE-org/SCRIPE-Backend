using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Queries.Audit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Audit log endpoints for viewing, searching, and exporting audit trail.
/// All endpoints are tenant-scoped via IDataScopeService.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize]
[BelongsToModule("System")]
[EnableRateLimiting("per-user")]
public class AuditController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;

    public AuditController(ISender mediator, IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
    }

    /// <summary>
    /// Get paginated audit logs with filtering
    /// </summary>
    [HttpGet("logs")]
    [PermissionRequired("audit.view")]
    [ProducesResponseType(typeof(PagedResult<AuditLogListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetLogs(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? eventType = null,
        [FromQuery] string? username = null,
        [FromQuery] string? entityType = null,
        [FromQuery] string? search = null,
        [FromQuery] string? correlationId = null,
        [FromQuery] DateTime? dateFrom = null,
        [FromQuery] DateTime? dateTo = null,
        [FromQuery] bool? isSuccess = null,
        CancellationToken ct = default
    )
    {
        // Input validation & sanitization
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        search = search?.Trim();
        username = username?.Trim();
        entityType = entityType?.Trim();
        eventType = eventType?.Trim();

        var query = new GetAuditLogsQuery(
            page,
            pageSize,
            eventType,
            username,
            entityType,
            search,
            correlationId,
            dateFrom,
            dateTo,
            isSuccess
        );

        var result = await _mediator.Send(query, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Lightweight activity summary for the Hub page side panel.
    /// Returns today's action count, yesterday's count (for trend %), and 4 recent items.
    /// </summary>
    [HttpGet("hub-summary")]
    [PermissionRequired("audit.view")]
    [ProducesResponseType(typeof(HubActivitySummaryResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetHubSummary(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetHubActivitySummaryQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get a single audit log entry with full detail (including old/new values diff)
    /// </summary>
    [HttpGet("logs/{id}")]
    [PermissionRequired("audit.view")]
    [ProducesResponseType(typeof(AuditLogDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetLogDetail(string id, CancellationToken ct)
    {
        var decryptedId = _idEncryption.TryDecrypt(id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return this.BadRequestError("Invalid audit log ID.", ErrorCodes.InvalidId);
        var result = await _mediator.Send(new GetAuditLogDetailQuery(decryptedId.Value), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Export audit logs as CSV, Excel, or PDF file download.
    /// Supports the same filters as GetLogs. Max 10,000 rows.
    /// Format: csv (default), excel (.xlsx), pdf (.pdf)
    /// </summary>
    [HttpGet("export")]
    [PermissionRequired("audit.export")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ExportLogs(
        [FromQuery] string format = "csv",
        [FromQuery] string? eventType = null,
        [FromQuery] string? username = null,
        [FromQuery] string? entityType = null,
        [FromQuery] string? search = null,
        [FromQuery] string? correlationId = null,
        [FromQuery] DateTime? dateFrom = null,
        [FromQuery] DateTime? dateTo = null,
        [FromQuery] bool? isSuccess = null,
        CancellationToken ct = default
    )
    {
        // Input sanitization
        search = search?.Trim();
        username = username?.Trim();
        entityType = entityType?.Trim();
        eventType = eventType?.Trim();
        format = format?.Trim().ToLowerInvariant() ?? "csv";

        var query = new ExportAuditLogsQuery(
            format,
            eventType,
            username,
            entityType,
            search,
            correlationId,
            dateFrom,
            dateTo,
            isSuccess
        );

        var result = await _mediator.Send(query, ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return File(result.Value.Data, result.Value.ContentType, result.Value.FileName);
    }
}
