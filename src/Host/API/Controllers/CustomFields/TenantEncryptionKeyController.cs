using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using CustomFields.Application.Commands;
using CustomFields.Application.DTOs;
using CustomFields.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Endpoints for tenant-level encryption key lifecycle, rewrap migrations, and audit logs.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/custom-fields/encryption")]
[BelongsToModule("CustomFields")]
[API.Filters.Resource("custom-fields")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public class TenantEncryptionKeyController : ControllerBase
{
    private readonly ISender _mediator;

    public TenantEncryptionKeyController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Gets current encryption status and key version distribution for the tenant.
    /// </summary>
    [HttpGet("status")]
    [PermissionRequired("custom-fields.manage-keys")]
    [ProducesResponseType(typeof(TenantEncryptionStatusDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStatus(
        [FromQuery] string? tenantCode = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new GetTenantEncryptionStatusQuery(tenantCode), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Initializes active encryption key (version 1) for the tenant.
    /// </summary>
    [HttpPost("initialize")]
    [PermissionRequired("custom-fields.manage-keys")]
    [ProducesResponseType(typeof(TenantEncryptionStatusDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Initialize(
        [FromBody] InitializeTenantEncryptionKeyCommand command,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Rotates the tenant encryption key to the next version and enqueues rewrap migration.
    /// </summary>
    [HttpPost("rotate")]
    [PermissionRequired("custom-fields.manage-keys")]
    [ProducesResponseType(typeof(MigrationSessionDto), StatusCodes.Status202Accepted)]
    public async Task<IActionResult> Rotate(
        [FromBody] RotateTenantEncryptionKeyCommand command,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Accepted(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Revokes the tenant encryption key to immediately block decryption.
    /// </summary>
    [HttpPost("revoke")]
    [PermissionRequired("custom-fields.manage-keys")]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    public async Task<IActionResult> Revoke(
        [FromBody] RevokeTenantEncryptionKeyCommand command,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Manually triggers or resumes a rewrap migration session for the tenant.
    /// </summary>
    [HttpPost("rewrap")]
    [HttpPost("rewrap/start")]
    [PermissionRequired("custom-fields.manage-keys")]
    [ProducesResponseType(typeof(MigrationSessionDto), StatusCodes.Status202Accepted)]
    public async Task<IActionResult> StartRewrap(
        [FromBody] StartTenantRewrapMigrationCommand command,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Accepted(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets progress of an active or historical rewrap migration session.
    /// </summary>
    [HttpGet("rewrap/{sessionId}")]
    [HttpGet("rewrap/{sessionId}/progress")]
    [PermissionRequired("custom-fields.manage-keys")]
    [ProducesResponseType(typeof(MigrationSessionDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRewrapProgress(
        [FromRoute] string sessionId,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new GetMigrationSessionProgressQuery(sessionId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Cancels an in-progress or pending rewrap migration session.
    /// </summary>
    [HttpPost("rewrap/{sessionId}/cancel")]
    [PermissionRequired("custom-fields.manage-keys")]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    public async Task<IActionResult> CancelRewrap(
        [FromRoute] string sessionId,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new CancelTenantRewrapMigrationCommand(sessionId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets paginated cryptographic audit events for the tenant.
    /// </summary>
    [HttpGet("audit-logs")]
    [PermissionRequired("custom-fields.manage-keys")]
    [ProducesResponseType(typeof(PagedResult<EncryptionAuditLogDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAuditLogs(
        [FromQuery] string? tenantCode = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Min(pageSize, 100);
        var result = await _mediator.Send(
            new GetEncryptionAuditLogsQuery(tenantCode, page, pageSize),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
