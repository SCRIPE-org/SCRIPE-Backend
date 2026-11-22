using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Academy.Application.Commands;
using Academy.Application.Contracts;
using Academy.Application.DTOs;
using Academy.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/academy")]
[Route("api/academy")]
[BelongsToModule("Academy")]
[Authorize]
[EnableRateLimiting("per-user")]
public sealed class AcademySportsController : ControllerBase
{
    private readonly ISender _mediator;

    public AcademySportsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Returns the canonical sports catalog with tenant enablement status and active program counts.
    /// Used by the Academy Setup -> Sports management view.
    /// </summary>
    [HttpGet("setup/sports")]
    [PermissionRequired("academy-programs.view")]
    [ProducesResponseType(typeof(IReadOnlyList<AcademySetupSportDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSetupSports(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetAcademySetupSportsQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Enables a canonical sport for this academy tenant.
    /// </summary>
    [HttpPost("setup/sports/{sportId:guid}/enable")]
    [PermissionRequired("academy-programs.update")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> EnableSport(Guid sportId, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new EnableAcademySportCommand(sportId), ct);
        return result.IsSuccess ? Ok(new { success = true }) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Disables a sport for this academy tenant.
    /// Rejects disabling if active programs exist for this sport.
    /// </summary>
    [HttpPost("setup/sports/{sportId:guid}/disable")]
    [PermissionRequired("academy-programs.update")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DisableSport(Guid sportId, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new DisableAcademySportCommand(sportId), ct);
        return result.IsSuccess ? Ok(new { success = true }) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Returns the list of enabled sports for this academy tenant.
    /// Used across Academy Programs, Athlete Intake, Offerings, and Add Sport Participation.
    /// </summary>
    [HttpGet("sports")]
    [PermissionRequired("academy-programs.view")]
    [ProducesResponseType(typeof(IReadOnlyList<SportDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTenantSports(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetAcademyTenantSportsQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
