using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Hrms.Application.Commands.Attendance;
using Hrms.Application.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// GPS-based mobile check-in and check-out endpoints with server-side construction-site geofence validation.
/// Biometric hardware integrations are explicitly excluded by scope.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/attendance/gps")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("attendance-records")]
[Authorize]
[EnableRateLimiting("per-user")]
public class GpsAttendanceController(ISender mediator) : ControllerBase
{
    [HttpPost("check-in")]
    [PermissionRequired("attendance-records.create")]
    public async Task<IActionResult> CheckIn(
        [FromBody] GpsPunchRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new RecordGpsCheckInCommand(request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("check-out")]
    [PermissionRequired("attendance-records.update")]
    public async Task<IActionResult> CheckOut(
        [FromBody] GpsPunchRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new RecordGpsCheckOutCommand(request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
