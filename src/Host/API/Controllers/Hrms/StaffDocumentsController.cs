using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Hrms.Application.Commands.StaffDocuments;
using Hrms.Application.DTOs;
using Hrms.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Classified employee document management endpoints (Sprint 03)
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("employee-documents")]
[Authorize]
[EnableRateLimiting("per-user")]
public class StaffDocumentsController : ControllerBase
{
    private readonly ISender _mediator;

    public StaffDocumentsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get all classified documents for a specific staff member
    /// </summary>
    [HttpGet("staff/{staffMemberId}")]
    [PermissionRequired("employee-documents.view")]
    public async Task<IActionResult> GetByStaffMember(
        string staffMemberId,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new GetStaffDocumentsByStaffMemberQuery(staffMemberId, sortBy, sortDirection),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Attach a new classified document to a staff member
    /// </summary>
    [HttpPost]
    [PermissionRequired("employee-documents.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateStaffDocumentRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new CreateStaffDocumentCommand(request), ct);
        return result.IsSuccess ? StatusCode(201, result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Generate an authorized download session for an employee document
    /// </summary>
    [HttpPost("{id}/download-session")]
    [PermissionRequired("employee-documents.view")]
    public async Task<IActionResult> CreateDownloadSession(
        string id,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new CreateStaffDocumentDownloadSessionCommand(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Delete a classified employee document
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("employee-documents.delete")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new DeleteStaffDocumentCommand(id), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
