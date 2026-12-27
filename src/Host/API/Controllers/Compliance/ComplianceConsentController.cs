using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Compliance.Application.Commands.Consent;
using Compliance.Application.DTOs;
using Compliance.Application.Queries.Consent;
using Compliance.Domain.Enums;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Compliance consent management endpoints.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/compliance/consent")]
[BelongsToModule("Compliance")]
[API.Filters.Resource("compliance_consent")]
[Authorize]
[EnableRateLimiting("per-user")]
public class ComplianceConsentController(
    ISender mediator,
    ICurrentUser currentUser,
    IIdEncryptionService idEnc
) : ControllerBase
{
    /// <summary>Record a consent grant or withdrawal for the authenticated subject.</summary>
    [HttpPost]
    [PermissionRequired("compliance_consent.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RecordConsent(
        [FromBody] RecordConsentRequest request,
        CancellationToken ct
    )
    {
        var tenantId = currentUser.TenantId ?? Guid.Empty;
        var subjectId = currentUser.Id;

        // Decrypt encrypted PurposeId from frontend before passing to domain
        var decryptedPurposeId = idEnc.TryDecrypt(request.PurposeId) ?? Guid.Empty;
        if (decryptedPurposeId == Guid.Empty)
            return this.BadRequestError("Invalid Purpose ID format.");

        var command = new RecordConsentCommand(
            TenantId: tenantId,
            SubjectType: currentUser.IsOperationalUser ? SubjectType.User : SubjectType.CustomerAccount,
            SubjectId: subjectId ?? Guid.Empty,
            PurposeId: decryptedPurposeId,
            Action: request.Action,
            ConsentVersion: request.ConsentVersion,
            IpAddress: HttpContext.Connection.RemoteIpAddress?.ToString(),
            UserAgent: Request.Headers.UserAgent.ToString(),
            CollectionMethod: request.CollectionMethod
        );

        var result = await mediator.Send(command, ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Get the current user's consent status across all purposes.</summary>
    [HttpGet("current")]
    [ProducesResponseType(typeof(List<ConsentStatusResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCurrentSubjectConsent(CancellationToken ct)
    {
        var subjectId = currentUser.Id ?? Guid.Empty;
        var tenantId = currentUser.TenantId ?? Guid.Empty;
        var query = new GetCurrentSubjectConsentQuery(
            subjectId,
            currentUser.IsOperationalUser ? SubjectType.User : SubjectType.CustomerAccount,
            tenantId
        );
        var result = await mediator.Send(query, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>User: view a specific subject's full consent history.</summary>
    [HttpGet("{subjectId}")]
    [PermissionRequired("compliance_consent.view")]
    [ProducesResponseType(typeof(List<ConsentStatusResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSubjectConsent(string subjectId, CancellationToken ct)
    {
        var tenantId = currentUser.TenantId ?? Guid.Empty;
        var decryptedSubjectId = idEnc.TryDecrypt(subjectId) ?? Guid.Empty;
        if (decryptedSubjectId == Guid.Empty)
            return this.BadRequestError("Invalid subject ID format.");
        var query = new GetCurrentSubjectConsentQuery(
            decryptedSubjectId,
            currentUser.IsOperationalUser ? SubjectType.User : SubjectType.CustomerAccount,
            tenantId
        );
        var result = await mediator.Send(query, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Get consent analytics — opt-in rates per purpose.</summary>
    [HttpGet("analytics")]
    [PermissionRequired("compliance_consent.view_analytics")]
    [ProducesResponseType(typeof(ConsentAnalyticsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetConsentAnalytics(CancellationToken ct)
    {
        var tenantId = currentUser.TenantId ?? Guid.Empty;
        var result = await mediator.Send(new GetConsentAnalyticsQuery(tenantId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
