using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Hrms.Application.Commands.PersonalRecords;
using Hrms.Application.DTOs;
using Hrms.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Staff personal records and statutory data endpoints (Sprint 03)
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("personal-records")]
[Authorize]
[EnableRateLimiting("per-user")]
public class StaffPersonalRecordsController : ControllerBase
{
    private readonly ISender _mediator;

    public StaffPersonalRecordsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get personal and statutory record for a specific staff member
    /// </summary>
    [HttpGet("staff/{staffMemberId}")]
    [PermissionRequired("personal-records.view")]
    public async Task<IActionResult> GetByStaffMember(
        string staffMemberId,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new GetStaffPersonalRecordQuery(staffMemberId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create or update personal and statutory record for a specific staff member
    /// </summary>
    [HttpPut("staff/{staffMemberId}")]
    [PermissionRequired("personal-records.update")]
    public async Task<IActionResult> Upsert(
        string staffMemberId,
        [FromBody] UpsertStaffPersonalRecordRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new UpsertStaffPersonalRecordCommand(staffMemberId, request),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
