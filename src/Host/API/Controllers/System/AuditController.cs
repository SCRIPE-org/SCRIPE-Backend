using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Queries.Audit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Tenant-scoped audit log endpoints for viewing, searching, and exporting the audit trail.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize]
[BelongsToModule("System")]
[EnableRateLimiting("per-user")]
public sealed class AuditController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;

    /// <summary>
    /// Initializes a new instance of the <see cref="AuditController"/> class.
    /// </summary>
    /// <param name="mediator">The AstraFlow mediator sender.</param>
    /// <param name="idEncryption">The identifier encryption service.</param>
    public AuditController(ISender mediator, IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
    }

    /// <summary>
    /// Gets paginated audit logs with optional filtering by event, actor, entity, correlation, and date range.
    /// </summary>
    /// <param name="page">The 1-based page number.</param>
    /// <param name="pageSize">The number of entries per page, clamped to 1..100.</param>
    /// <param name="eventType">Optional event type filter.</param>
    /// <param name="username">Optional actor username filter.</param>
    /// <param name="entityType">Optional entity type filter.</param>
    /// <param name="search">Optional full-text search term.</param>
    /// <param name="correlationId">Optional correlation identifier filter.</param>
    /// <param name="dateFrom">Optional UTC start date boundary.</param>
    /// <param name="dateTo">Optional UTC end date boundary.</param>
    /// <param name="isSuccess">Optional success outcome filter.</param>
    /// <param name="sortBy">Optional allowlisted column sort key.</param>
    /// <param name="sortDirection">Optional sort direction (<c>asc</c> or <c>desc</c>).</param>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns>A paginated list of audit log summaries.</returns>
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
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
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
            isSuccess,
            sortBy,
            sortDirection
        );

        var result = await _mediator.Send(query, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets a lightweight activity summary for the Hub page side panel.
    /// </summary>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns>Today's count, yesterday's count, and four recent audit items.</returns>
    [HttpGet("hub-summary")]
    [PermissionRequired("audit.view")]
    [ProducesResponseType(typeof(HubActivitySummaryResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetHubSummary(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetHubActivitySummaryQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets a single audit log entry with full detail including old and new value diffs.
    /// </summary>
    /// <param name="id">The encrypted audit log entry identifier.</param>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns>The full audit log detail payload.</returns>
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
    /// Exports filtered audit logs as a CSV, Excel (.xlsx), or PDF (.pdf) file download (max 10,000 rows).
    /// </summary>
    /// <param name="format">Export file format (csv, excel, or pdf).</param>
    /// <param name="eventType">Optional event type filter.</param>
    /// <param name="username">Optional actor username filter.</param>
    /// <param name="entityType">Optional entity type filter.</param>
    /// <param name="search">Optional full-text search term.</param>
    /// <param name="correlationId">Optional correlation identifier filter.</param>
    /// <param name="dateFrom">Optional UTC start date boundary.</param>
    /// <param name="dateTo">Optional UTC end date boundary.</param>
    /// <param name="isSuccess">Optional success outcome filter.</param>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns>The generated export file stream and metadata.</returns>
    [HttpGet("export")]
    [PermissionRequired("audit.export")]
    [EnableRateLimiting("export-heavy")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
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

        HttpContext.Items[FieldLevelSecurityKeys.SelfEnforced] = true;
        return File(result.Value.Data, result.Value.ContentType, result.Value.FileName);
    }
}
