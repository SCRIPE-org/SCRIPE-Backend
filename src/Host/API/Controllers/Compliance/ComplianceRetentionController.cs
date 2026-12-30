using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Compliance.Application.Commands.Retention;
using Compliance.Application.DTOs;
using Compliance.Application.Queries.Retention;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Compliance retention policies management endpoints.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/compliance/retention")]
[BelongsToModule("Compliance")]
[API.Filters.Resource("compliance_retention")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public class ComplianceRetentionController(
    ISender mediator,
    ICurrentUser currentUser,
    IIdEncryptionService idEnc
) : ControllerBase
{
    /// <summary>Get tenant's retention policies.</summary>
    [HttpGet]
    [PermissionRequired("compliance_retention.view")]
    [ProducesResponseType(typeof(List<RetentionPolicyResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRetentionPolicies(CancellationToken ct)
    {
        var tenantId = currentUser.TenantId ?? Guid.Empty;
        var result = await mediator.Send(new GetRetentionPoliciesQuery(tenantId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Update a retention policy (within guardrails).</summary>
    [HttpPut("{id}")]
    [PermissionRequired("compliance_retention.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> UpdateRetentionPolicy(
        string id,
        [FromBody] UpdateRetentionPolicyRequest request,
        CancellationToken ct
    )
    {
        var tenantId = currentUser.TenantId ?? Guid.Empty;
        var policyId = idEnc.TryDecrypt(id) ?? Guid.Empty;
        if (policyId == Guid.Empty)
            return this.BadRequestError("Invalid Policy ID format.");
        var command = new UpdateRetentionPolicyCommand(
            tenantId,
            policyId,
            request.RetentionDays,
            request.ExpiryAction,
            request.IsActive
        );
        var result = await mediator.Send(command, ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Get retention job execution history.</summary>
    [HttpGet("executions")]
    [PermissionRequired("compliance_retention.view")]
    [ProducesResponseType(typeof(List<RetentionExecutionResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRetentionExecutions(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Min(pageSize, 100);
        var tenantId = currentUser.TenantId ?? Guid.Empty;
        var result = await mediator.Send(
            new GetRetentionExecutionsQuery(tenantId, page, pageSize),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Create a retention policy.</summary>
    [HttpPost]
    [PermissionRequired("compliance_retention.manage")]
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> CreateRetentionPolicy(
        [FromBody] CreateRetentionPolicyRequest request,
        CancellationToken ct
    )
    {
        // Not coalesced to Guid.Empty: null here is a legitimate global-template request from a
        // platform-level caller (see CreateRetentionPolicyCommandHandler's Pattern-B quota skip).
        // The feature-check pipeline behavior already rejects any other no-tenant caller upstream.
        var command =
            new global::Compliance.Application.Commands.Retention.CreateRetentionPolicyCommand(
                currentUser.TenantId,
                request.Category,
                request.Name,
                request.Description,
                request.RetentionDays,
                request.ExpiryAction,
                request.IsActive
            );
        var result = await mediator.Send(command, ct);
        return result.IsSuccess ? Ok(idEnc.Encrypt(result.Value)) : this.ErrorResult(result.Error);
    }

    /// <summary>Delete a retention policy.</summary>
    [HttpDelete("{id}")]
    [PermissionRequired("compliance_retention.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteRetentionPolicy(string id, CancellationToken ct)
    {
        var tenantId = currentUser.TenantId ?? Guid.Empty;
        var policyId = idEnc.TryDecrypt(id) ?? Guid.Empty;
        if (policyId == Guid.Empty)
            return this.BadRequestError("Invalid Policy ID format.");
        var result = await mediator.Send(
            new global::Compliance.Application.Commands.Retention.DeleteRetentionPolicyCommand(
                tenantId,
                policyId
            ),
            ct
        );
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
