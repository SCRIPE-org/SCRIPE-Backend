using Asp.Versioning;
using Compliance.Application.Queries.Regulations;
using Compliance.Application.DTOs;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Core.Application.Messaging;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Compliance regulation profiles endpoints.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/compliance/regulations")]
[BelongsToModule("Compliance")]
[Authorize]
[EnableRateLimiting("per-user")]
public class ComplianceRegulationsController(IMediator mediator) : ControllerBase
{
    /// <summary>Get all active regulation profiles (GDPR, CCPA, etc.)</summary>
    [HttpGet]
    [PermissionRequired("compliance_regulations.view")]
    [ProducesResponseType(typeof(List<RegulationProfileResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRegulations(CancellationToken ct)
    {
        var result = await mediator.Send(new GetRegulationsQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Get regulation by ID including consent purposes.</summary>
    [HttpGet("{id}")]
    [PermissionRequired("compliance_regulations.view")]
    [ProducesResponseType(typeof(RegulationProfileResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRegulationById(string id, CancellationToken ct)
    {
        // Accepts encrypted ID or regulation code (handled inside the query handler)
        var result = await mediator.Send(new GetRegulationByIdQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    /// <summary>Create a new regulation profile.</summary>
    [HttpPost]
    [PermissionRequired("compliance_regulations.manage")]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateRegulation([FromBody] CreateRegulationRequest request, CancellationToken ct)
    {
        var command = new global::Compliance.Application.Commands.Regulations.CreateRegulationCommand(
            request.Code, request.Name, request.Jurisdiction, request.DsrDeadlineDays,
            request.DefaultRetentionJson, request.ReferenceUrl, request.IsActive);
        var result = await mediator.Send(command, ct);
        return result.IsSuccess ? CreatedAtAction(nameof(GetRegulationById), new { id = result.Value }, result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Update an existing regulation profile.</summary>
    [HttpPut("{id}")]
    [PermissionRequired("compliance_regulations.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateRegulation(Guid id, [FromBody] UpdateRegulationRequest request, CancellationToken ct)
    {
        var command = new global::Compliance.Application.Commands.Regulations.UpdateRegulationCommand(
            id, request.Code, request.Name, request.Jurisdiction, request.DsrDeadlineDays,
            request.DefaultRetentionJson, request.ReferenceUrl, request.IsActive);
        var result = await mediator.Send(command, ct);
        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Delete a regulation profile.</summary>
    [HttpDelete("{id}")]
    [PermissionRequired("compliance_regulations.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteRegulation(Guid id, CancellationToken ct)
    {
        var result = await mediator.Send(new global::Compliance.Application.Commands.Regulations.DeleteRegulationCommand(id), ct);
        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Add a consent purpose to a regulation.</summary>
    [HttpPost("{id}/purposes")]
    [PermissionRequired("compliance_regulations.manage")]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    public async Task<IActionResult> AddConsentPurpose(Guid id, [FromBody] AddConsentPurposeRequest request, CancellationToken ct)
    {
        var command = new global::Compliance.Application.Commands.Regulations.AddConsentPurposeCommand(
            id, request.Key, request.Name, request.Description, request.LegalBasis, request.IsRequired, request.SortOrder);
        var result = await mediator.Send(command, ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Update a consent purpose.</summary>
    [HttpPut("{id}/purposes/{purposeId}")]
    [PermissionRequired("compliance_regulations.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateConsentPurpose(Guid id, Guid purposeId, [FromBody] UpdateConsentPurposeRequest request, CancellationToken ct)
    {
        var command = new global::Compliance.Application.Commands.Regulations.UpdateConsentPurposeCommand(
            purposeId, request.Key, request.Name, request.Description, request.LegalBasis, request.IsRequired, request.SortOrder);
        var result = await mediator.Send(command, ct);
        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Remove a consent purpose.</summary>
    [HttpDelete("{id}/purposes/{purposeId}")]
    [PermissionRequired("compliance_regulations.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RemoveConsentPurpose(Guid id, Guid purposeId, CancellationToken ct)
    {
        var result = await mediator.Send(new global::Compliance.Application.Commands.Regulations.RemoveConsentPurposeCommand(purposeId), ct);
        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }
}
