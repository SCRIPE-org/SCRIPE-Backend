using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Hrms.Application.Commands;
using Hrms.Application.DTOs;
using Hrms.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// StaffMember / Employee management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("staff-members")]
[Authorize]
[EnableRateLimiting("per-user")]
public class StaffMembersController : ControllerBase
{
    private readonly ISender _mediator;

    public StaffMembersController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of staffMembers (Employee Directory)
    /// </summary>
    [HttpGet]
    [PermissionRequired("staff-members.view")]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? homeBranchId = null,
        [FromQuery] string? primaryDepartmentId = null,
        [FromQuery] string? status = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        // P5.3: Cap pageSize to prevent abuse
        pageSize = Math.Min(pageSize, 100);

        var query = new GetStaffMembersQuery(
            page,
            pageSize,
            search,
            homeBranchId,
            primaryDepartmentId,
            status,
            sortBy,
            sortDirection
        );
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get staffMember by ID (Employee Profile)
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("staff-members.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var query = new GetStaffMemberByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new staffMember (Quick Add Employee)
    /// </summary>
    [HttpPost]
    [PermissionRequired("staff-members.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateStaffMemberRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateStaffMemberCommand(
            request.IdentityUserId,
            request.FirstName,
            request.LastName,
            request.Email,
            request.Phone,
            request.JobTitle,
            request.EmployeeCode,
            request.HireDate,
            request.HomeBranchId,
            request.PrimaryDepartmentId,
            request.AdditionalDepartmentIds,
            request.JobDefinitionId,
            request.JobGradeId,
            request.DirectManagerId,
            request.IsActive,
            ProbationStartDate: request.ProbationStartDate,
            ProbationEndDate: request.ProbationEndDate,
            FullName: request.FullName,
            WorkerCategory: request.WorkerCategory,
            TradeSpecialty: request.TradeSpecialty,
            SubcontractorName: request.SubcontractorName,
            SubcontractReference: request.SubcontractReference,
            IsSubjectToSocialInsurance: request.IsSubjectToSocialInsurance
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Value },
            new { id = result.Value }
        );
    }

    /// <summary>
    /// Update an existing staffMember (Employee Profile)
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("staff-members.update")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateStaffMemberRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateStaffMemberCommand(
            id,
            request.IdentityUserId,
            request.FirstName,
            request.LastName,
            request.Email,
            request.Phone,
            request.JobTitle,
            request.EmployeeCode,
            request.HireDate,
            request.HomeBranchId,
            request.PrimaryDepartmentId,
            request.AdditionalDepartmentIds,
            request.JobDefinitionId,
            request.JobGradeId,
            request.DirectManagerId,
            request.IsActive,
            FullName: request.FullName,
            Status: request.Status,
            ClearFields: request.ClearFields,
            ProvidedFields: request.ProvidedFields
        )
        {
            RowVersion = request.RowVersion,
        };
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return NoContent();
    }

    /// <summary>
    /// Delete a staffMember (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("staff-members.delete")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        var command = new DeleteStaffMemberCommand(id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Transfer an employee to a new branch and/or departments
    /// </summary>
    [HttpPost("{id}/transfer")]
    [PermissionRequired("staff-members.update")]
    public async Task<IActionResult> Transfer(
        string id,
        [FromBody] TransferEmployeeRequest request,
        CancellationToken ct = default
    )
    {
        var command = new TransferEmployeeCommand(
            id,
            request.NewHomeBranchId,
            request.NewPrimaryDepartmentId,
            request.NewAdditionalDepartmentIds,
            request.EffectiveDate,
            request.Reason,
            request.Notes
        );
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Change an employee's job definition, grade, or title (including promotions)
    /// </summary>
    [HttpPost("{id}/change-job")]
    [PermissionRequired("staff-members.update")]
    public async Task<IActionResult> ChangeJob(
        string id,
        [FromBody] ChangeEmployeeJobRequest request,
        CancellationToken ct = default
    )
    {
        var command = new ChangeEmployeeJobCommand(
            id,
            request.NewJobDefinitionId,
            request.NewJobGradeId,
            request.NewJobTitle,
            request.EffectiveDate,
            request.IsPromotion,
            request.Reason,
            request.Notes
        );
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Change an employee's direct manager
    /// </summary>
    [HttpPost("{id}/change-manager")]
    [PermissionRequired("staff-members.update")]
    public async Task<IActionResult> ChangeManager(
        string id,
        [FromBody] ChangeEmployeeManagerRequest request,
        CancellationToken ct = default
    )
    {
        var command = new ChangeEmployeeManagerCommand(
            id,
            request.NewDirectManagerId,
            request.EffectiveDate,
            request.Reason,
            request.Notes
        );
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Record a probation period evaluation
    /// </summary>
    [HttpPost("{id}/evaluate-probation")]
    [PermissionRequired("staff-members.update")]
    public async Task<IActionResult> EvaluateProbation(
        string id,
        [FromBody] EvaluateProbationRequest request,
        CancellationToken ct = default
    )
    {
        var command = new EvaluateProbationCommand(
            id,
            request.Outcome,
            request.NewProbationEndDate,
            request.Notes
        );
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Terminate an employee under explicit HR control
    /// </summary>
    [HttpPost("{id}/terminate")]
    [PermissionRequired("staff-members.update")]
    public async Task<IActionResult> Terminate(
        string id,
        [FromBody] TerminateEmploymentRequest request,
        CancellationToken ct = default
    )
    {
        var command = new TerminateEmploymentCommand(
            id,
            request.EndDate,
            request.TerminationReason,
            request.TerminationNotes
        );
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get dated employment lifecycle history for an employee
    /// </summary>
    [HttpGet("{id}/history")]
    [PermissionRequired("staff-members.view")]
    public async Task<IActionResult> GetHistory(
        string id,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        var query = new GetStaffMemberHistoryQuery(id, sortBy, sortDirection);
        var result = await _mediator.Send(query, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
