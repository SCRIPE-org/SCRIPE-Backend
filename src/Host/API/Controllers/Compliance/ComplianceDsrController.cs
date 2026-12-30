using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Compliance.Application.Commands.Dsr;
using Compliance.Application.Common;
using Compliance.Application.DTOs;
using Compliance.Application.Queries.Dsr;
using Compliance.Domain.Enums;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Compliance Data Subject Requests (DSR) management endpoints.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/compliance/dsr")]
[BelongsToModule("Compliance")]
[API.Filters.Resource("compliance_dsr")]
[Authorize]
[EnableRateLimiting("per-user")]
public class ComplianceDsrController(
    ISender mediator,
    ICurrentUser currentUser,
    IIdEncryptionService idEnc
) : ControllerBase
{
    /// <summary>Get paginated list of DSRs with filters.</summary>
    [HttpGet]
    [PermissionRequired("compliance_dsr.view")]
    [ProducesResponseType(typeof(PagedResult<DsrListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDsrList(
        [FromQuery] DsrStatus? status,
        [FromQuery] DsrRequestType? requestType,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        CancellationToken ct = default
    )
    {
        PaginationBounds.Normalize(ref page, ref pageSize);
        var tenantId = ResolveScopedTenantId();
        var result = await mediator.Send(
            new GetDsrListQuery(tenantId, status, requestType, page, pageSize, search),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>User: submit a DSR on behalf of a data subject.</summary>
    [HttpPost]
    [PermissionRequired("compliance_dsr.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SubmitDsr(
        [FromBody] SubmitDsrRequest request,
        CancellationToken ct = default
    )
    {
        var command = new SubmitDsrCommand(
            TenantId: ResolveScopedTenantId(),
            SubjectType: request.SubjectType ?? SubjectType.User,
            SubjectId: request.SubjectId ?? currentUser.Id ?? Guid.Empty,
            SubjectEmail: request.SubjectEmail ?? currentUser.GetClaim("email") ?? string.Empty,
            RequestType: request.RequestType,
            RegulationCode: request.RegulationCode,
            RequesterNotes: request.RequesterNotes
        );

        var result = await mediator.Send(command, ct);
        return result.IsSuccess
            ? Created($"/api/v1/compliance/dsr/{result.Value}", new { id = result.Value })
            : this.ErrorResult(result.Error);
    }

    /// <summary>Self-service: authenticated user submits a DSR for their own data.</summary>
    [HttpPost("self-service")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SubmitSelfServiceDsr(
        [FromBody] SubmitDsrRequest request,
        CancellationToken ct
    )
    {
        // Determine the subject type from the caller's JWT role.
        // Operational users (IsOperationalUser JWT) have SubjectType.User;
        // customer accounts (client-facing JWT) have SubjectType.CustomerAccount.
        var subjectType = currentUser.IsOperationalUser ? SubjectType.User : SubjectType.CustomerAccount;

        var selfServiceTenantId = ResolveSelfServiceTenantId();
        var command = new SubmitDsrCommand(
            TenantId: selfServiceTenantId,
            SubjectType: subjectType,
            SubjectId: currentUser.Id ?? Guid.Empty,
            SubjectEmail: currentUser.GetClaim("email") ?? currentUser.Username ?? string.Empty,
            RequestType: request.RequestType,
            RegulationCode: request.RegulationCode,
            RequesterNotes: request.RequesterNotes
        );

        var result = await mediator.Send(command, ct);
        return result.IsSuccess
            ? Created($"/api/v1/compliance/dsr/{result.Value}", new { id = result.Value })
            : this.ErrorResult(result.Error);
    }

    /// <summary>Get full DSR detail including status history and module executions.</summary>
    [HttpGet("{id}")]
    [PermissionRequired("compliance_dsr.view")]
    [ProducesResponseType(typeof(DsrDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDsrById(string id, CancellationToken ct)
    {
        var dsrId = idEnc.TryDecrypt(id) ?? Guid.Empty;
        if (dsrId == Guid.Empty)
            return this.BadRequestError("Invalid DSR ID format.");
        var tenantId = ResolveScopedTenantId();
        var result = await mediator.Send(new GetDsrByIdQuery(dsrId, tenantId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>User: approve or reject a DSR.</summary>
    [HttpPost("{id}/review")]
    [PermissionRequired("compliance_dsr.review")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ReviewDsr(
        string id,
        [FromBody] ReviewDsrRequest request,
        CancellationToken ct
    )
    {
        var dsrId = idEnc.TryDecrypt(id) ?? Guid.Empty;
        if (dsrId == Guid.Empty)
            return this.BadRequestError("Invalid DSR ID format.");
        var command = new ReviewDsrCommand(
            dsrId,
            request.IsApproved,
            currentUser.Id ?? Guid.Empty,
            request.Resolution
        );
        var result = await mediator.Send(command, ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Nuclear gate: confirm erasure with password + email code verification.</summary>
    [HttpPost("{id}/confirm-erasure")]
    [PermissionRequired("compliance_dsr.execute")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ConfirmErasure(string id, CancellationToken ct)
    {
        var dsrId = idEnc.TryDecrypt(id) ?? Guid.Empty;
        if (dsrId == Guid.Empty)
            return this.BadRequestError("Invalid DSR ID format.");
        var result = await mediator.Send(
            new ConfirmErasureCommand(dsrId, currentUser.Id ?? Guid.Empty),
            ct
        );
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Download the assembled DSR export payload.
    /// Accessible to <c>compliance_dsr.view</c> operators and verified self-service DSR owners
    /// (enforced in <see cref="GetDsrExportDownloadQueryHandler"/>).
    /// </summary>
    [HttpGet("{id}/download")]
    [EnableRateLimiting("export-heavy")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DownloadExport(string id, CancellationToken ct)
    {
        var dsrId = idEnc.TryDecrypt(id) ?? Guid.Empty;
        if (dsrId == Guid.Empty)
            return this.BadRequestError("Invalid DSR ID format.");
        var tenantId = ResolveScopedTenantId();
        var result = await mediator.Send(new GetDsrExportDownloadQuery(dsrId, tenantId), ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        if (HttpContext?.Items is not null)
            HttpContext.Items[FieldLevelSecurityKeys.SelfEnforced] = true;
        if (Response?.Headers is not null)
            Response.Headers.XContentTypeOptions = "nosniff";
        return File(result.Value.Content, result.Value.ContentType, result.Value.FileName);
    }

    /// <summary>Cancel a pending or approved DSR.</summary>
    [HttpPost("{id}/cancel")]
    [PermissionRequired("compliance_dsr.cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CancelDsr(
        string id,
        [FromBody] string? reason,
        CancellationToken ct
    )
    {
        var dsrId = idEnc.TryDecrypt(id) ?? Guid.Empty;
        if (dsrId == Guid.Empty)
            return this.BadRequestError("Invalid DSR ID format.");
        var result = await mediator.Send(
            new CancelDsrCommand(dsrId, currentUser.Id ?? Guid.Empty, reason),
            ct
        );
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    private Guid? ResolveScopedTenantId() =>
        ComplianceTenantScopeHelper.ResolveScopedTenantId(currentUser);

    private Guid? ResolveSelfServiceTenantId()
    {
        if (currentUser.ClaimTenantId.HasValue)
        {
            return currentUser.ClaimTenantId;
        }

        if (ComplianceTenantScopeHelper.IsPlatformCaller(currentUser))
        {
            return null;
        }

        return currentUser.TenantId ?? Guid.Empty;
    }
}
