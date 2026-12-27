using Academy.Application.DTOs;
using Academy.Application.Queries;
using API.Extensions;
using API.Filters;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Sovereign Academy overview and operations controller.
/// Authoritative PBAC check via [PermissionRequired("academy-overview.view")] and
/// feature check via Academy.Enabled (IRequireFeature).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/academy/overview")]
[BelongsToModule("Academy")]
[Resource("academy-overview")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class AcademyOverviewController : ControllerBase
{
    private readonly ISender _mediator;

    public AcademyOverviewController(ISender mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    [PermissionRequired("academy-overview.view")]
    [ProducesResponseType(typeof(AcademyOverviewResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetOverview(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetAcademyOverviewQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
