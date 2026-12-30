using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Compliance.Application.Commands.Regulations;
using Compliance.Application.DTOs;
using Compliance.Application.Queries.Regulations;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Compliance regulation profiles endpoints.
/// Only accessible to users — regulations are platform/tenant-level governance data.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/compliance/regulations")]
[BelongsToModule("Compliance")]
[API.Filters.Resource("compliance_regulations")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public class ComplianceRegulationsController(ISender mediator, IIdEncryptionService idEnc)
    : ControllerBase
{
    /// <summary>Get all active regulation profiles (GDPR, CCPA, etc.)</summary>
    [HttpGet]
    [PermissionRequired("compliance_regulations.view")]
    [ProducesResponseType(typeof(List<RegulationProfileResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRegulations(CancellationToken ct)
    {
        var result = await mediator.Send(new GetRegulationsQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Get regulation by encrypted ID or regulation code (e.g. "GDPR").</summary>
    [HttpGet("{id}")]
    [PermissionRequired("compliance_regulations.view")]
    [ProducesResponseType(typeof(RegulationProfileResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetRegulationById(string id, CancellationToken ct)
    {
        // Accepts encrypted ID or regulation code (handled inside the query handler)
        var result = await mediator.Send(new GetRegulationByIdQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Create a new regulation profile.</summary>
    [HttpPost]
    [PermissionRequired("compliance_regulations.manage")]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> CreateRegulation(
        [FromBody] CreateRegulationRequest request,
        CancellationToken ct
    )
    {
        var command = new CreateRegulationCommand(
            request.Code,
            request.Name,
            request.Jurisdiction,
            request.DsrDeadlineDays,
            request.DefaultRetentionJson,
            request.ReferenceUrl,
            request.IsActive
        );
        var result = await mediator.Send(command, ct);
        return result.IsSuccess
            ? CreatedAtAction(
                nameof(GetRegulationById),
                new { id = idEnc.Encrypt(result.Value) },
                idEnc.Encrypt(result.Value)
            )
            : this.ErrorResult(result.Error);
    }

    /// <summary>Update an existing regulation profile.</summary>
    [HttpPut("{id}")]
    [PermissionRequired("compliance_regulations.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateRegulation(
        string id,
        [FromBody] UpdateRegulationRequest request,
        CancellationToken ct
    )
    {
        var regulationId = idEnc.TryDecrypt(id) ?? Guid.Empty;
        if (regulationId == Guid.Empty)
            return this.BadRequestError("Invalid regulation ID format.");
        var command = new UpdateRegulationCommand(
            regulationId,
            request.Code,
            request.Name,
            request.Jurisdiction,
            request.DsrDeadlineDays,
            request.DefaultRetentionJson,
            request.ReferenceUrl,
            request.IsActive
        );
        var result = await mediator.Send(command, ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Delete a regulation profile.</summary>
    [HttpDelete("{id}")]
    [PermissionRequired("compliance_regulations.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteRegulation(string id, CancellationToken ct)
    {
        var regulationId = idEnc.TryDecrypt(id) ?? Guid.Empty;
        if (regulationId == Guid.Empty)
            return this.BadRequestError("Invalid regulation ID format.");
        var result = await mediator.Send(new DeleteRegulationCommand(regulationId), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Add a consent purpose to a regulation.</summary>
    [HttpPost("{id}/purposes")]
    [PermissionRequired("compliance_regulations.manage")]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddConsentPurpose(
        string id,
        [FromBody] AddConsentPurposeRequest request,
        CancellationToken ct
    )
    {
        var regulationId = idEnc.TryDecrypt(id) ?? Guid.Empty;
        if (regulationId == Guid.Empty)
            return this.BadRequestError("Invalid regulation ID format.");
        var command = new AddConsentPurposeCommand(
            regulationId,
            request.Key,
            request.Name,
            request.Description,
            request.LegalBasis,
            request.IsRequired,
            request.SortOrder
        );
        var result = await mediator.Send(command, ct);
        return result.IsSuccess ? Ok(idEnc.Encrypt(result.Value)) : this.ErrorResult(result.Error);
    }

    /// <summary>Update a consent purpose.</summary>
    [HttpPut("{id}/purposes/{purposeId}")]
    [PermissionRequired("compliance_regulations.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateConsentPurpose(
        string id,
        string purposeId,
        [FromBody] UpdateConsentPurposeRequest request,
        CancellationToken ct
    )
    {
        var decryptedPurposeId = idEnc.TryDecrypt(purposeId) ?? Guid.Empty;
        if (decryptedPurposeId == Guid.Empty)
            return this.BadRequestError("Invalid purpose ID format.");
        var command = new UpdateConsentPurposeCommand(
            decryptedPurposeId,
            request.Key,
            request.Name,
            request.Description,
            request.LegalBasis,
            request.IsRequired,
            request.SortOrder
        );
        var result = await mediator.Send(command, ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Remove a consent purpose from a regulation.</summary>
    [HttpDelete("{id}/purposes/{purposeId}")]
    [PermissionRequired("compliance_regulations.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveConsentPurpose(
        string id,
        string purposeId,
        CancellationToken ct
    )
    {
        var decryptedPurposeId = idEnc.TryDecrypt(purposeId) ?? Guid.Empty;
        if (decryptedPurposeId == Guid.Empty)
            return this.BadRequestError("Invalid purpose ID format.");
        var result = await mediator.Send(new RemoveConsentPurposeCommand(decryptedPurposeId), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
