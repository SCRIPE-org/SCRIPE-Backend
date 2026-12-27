using Academy.Application.Commands;
using Academy.Application.Queries;
using API.Controllers.SportsCore;
using API.Extensions;
using API.Filters;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/academy")]
[BelongsToModule("Academy")]
[Resource("academy-programs")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class AcademySportsController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;

    public AcademySportsController(ISender mediator, IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
    }

    /// <summary>
    /// Returns the canonical sports catalog with tenant enablement status and active program counts.
    /// Used by the Academy Setup -> Sports management view.
    /// </summary>
    [HttpGet("setup/sports")]
    [PermissionRequired("academy-programs.view")]
    [ProducesResponseType(
        typeof(IReadOnlyList<AcademySetupSportWireResponse>),
        StatusCodes.Status200OK
    )]
    public async Task<IActionResult> GetSetupSports(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetAcademySetupSportsQuery(), ct);
        return result.IsSuccess
            ? Ok(
                result
                    .Value.Select(s => AcademyWireMapping.MapSetupSport(_idEncryption, s))
                    .ToList()
            )
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Enables a canonical sport for this academy tenant.
    /// </summary>
    [HttpPost("setup/sports/{sportId}/enable")]
    [PermissionRequired("academy-programs.update")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> EnableSport(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid sportId,
        CancellationToken ct = default
    )
    {
        if (sportId == Guid.Empty)
        {
            return this.ErrorResult(
                Error.Validation(ErrorCodes.InvalidId, "Invalid sport identifier.")
            );
        }

        var result = await _mediator.Send(new EnableAcademySportCommand(sportId), ct);
        return result.IsSuccess ? Ok(new { success = true }) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Disables a sport for this academy tenant.
    /// Rejects disabling if active programs exist for this sport.
    /// </summary>
    [HttpPost("setup/sports/{sportId}/disable")]
    [PermissionRequired("academy-programs.update")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DisableSport(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid sportId,
        CancellationToken ct = default
    )
    {
        if (sportId == Guid.Empty)
        {
            return this.ErrorResult(
                Error.Validation(ErrorCodes.InvalidId, "Invalid sport identifier.")
            );
        }

        var result = await _mediator.Send(new DisableAcademySportCommand(sportId), ct);
        return result.IsSuccess ? Ok(new { success = true }) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Returns the list of enabled sports for this academy tenant.
    /// Used across Academy Programs, Athlete Intake, Offerings, and Add Sport Participation.
    /// </summary>
    [HttpGet("sports")]
    [PermissionRequired("academy-programs.view")]
    [ProducesResponseType(typeof(IReadOnlyList<SportResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTenantSports(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetAcademyTenantSportsQuery(), ct);
        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        IReadOnlyList<SportResponse> response = result
            .Value.Select(s => new SportResponse(
                AcademyWireMapping.EncryptReq(_idEncryption, s.Id),
                s.Code,
                s.NameEn,
                s.NameAr,
                s.DescriptionEn,
                s.DescriptionAr,
                s.IsActive
            ))
            .ToList();
        return Ok(response);
    }
}
