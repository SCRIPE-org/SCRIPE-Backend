using Asp.Versioning;
using Compliance.Application.Queries.Regulations;
using Compliance.Application.DTOs;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers.Compliance;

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
}
