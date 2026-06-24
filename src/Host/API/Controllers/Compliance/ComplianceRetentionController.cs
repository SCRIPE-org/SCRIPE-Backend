
using Asp.Versioning;
using Compliance.Application.Commands.Retention;
using Compliance.Application.Queries.Retention;
using Compliance.Application.DTOs;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using AstraFlow.Mediator;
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
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class ComplianceRetentionController(ISender mediator, ICurrentUser currentUser, IIdEncryptionService idEnc) : ControllerBase
{
    /// <summary>Get tenant's retention policies.</summary>
    [HttpGet]
    [PermissionRequired("compliance_retention.view")]
    [ProducesResponseType(typeof(List<RetentionPolicyResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRetentionPolicies(CancellationToken ct)
    {
        var tenantId = currentUser.TenantId ?? Guid.Empty;
        var result = await mediator.Send(new GetRetentionPoliciesQuery(tenantId), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Update a retention policy (within guardrails).</summary>
    [HttpPut]
    [PermissionRequired("compliance_retention.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateRetentionPolicy(
        [FromBody] UpdateRetentionPolicyRequest request,
        CancellationToken ct)
    {
        var tenantId = currentUser.TenantId ?? Guid.Empty;
        // Decrypt encrypted PolicyId from frontend before passing to domain
        var policyId = idEnc.TryDecrypt(request.PolicyId) ?? Guid.Empty;
        if (policyId == Guid.Empty)
            return BadRequest(new { error = "Invalid Policy ID format." });
        var command = new UpdateRetentionPolicyCommand(
            tenantId, policyId, request.RetentionDays, request.ExpiryAction, request.IsActive);
        var result = await mediator.Send(command, ct);
        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Get retention job execution history.</summary>
    [HttpGet("executions")]
    [PermissionRequired("compliance_retention.view")]
    [ProducesResponseType(typeof(List<RetentionExecutionResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRetentionExecutions(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        pageSize = Math.Min(pageSize, 100);
        var tenantId = currentUser.TenantId ?? Guid.Empty;
        var result = await mediator.Send(new GetRetentionExecutionsQuery(tenantId, page, pageSize), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Create a retention policy.</summary>
    [HttpPost]
    [PermissionRequired("compliance_retention.manage")]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateRetentionPolicy([FromBody] CreateRetentionPolicyRequest request, CancellationToken ct)
    {
        var tenantId = currentUser.TenantId ?? Guid.Empty;
        var command = new global::Compliance.Application.Commands.Retention.CreateRetentionPolicyCommand(
            tenantId, request.Category, request.Name, request.Description,
            request.RetentionDays, request.ExpiryAction, request.IsActive);
        var result = await mediator.Send(command, ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Delete a retention policy.</summary>
    [HttpDelete("{id}")]
    [PermissionRequired("compliance_retention.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteRetentionPolicy(string id, CancellationToken ct)
    {
        var tenantId = currentUser.TenantId ?? Guid.Empty;
        var policyId = idEnc.TryDecrypt(id) ?? Guid.Empty;
        if (policyId == Guid.Empty)
            return BadRequest(new { error = "Invalid Policy ID format." });
        var result = await mediator.Send(new global::Compliance.Application.Commands.Retention.DeleteRetentionPolicyCommand(tenantId, policyId), ct);
        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }
}

