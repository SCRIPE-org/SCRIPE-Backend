using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Hrms.Application.Commands.Recruitment;
using Hrms.Application.DTOs;
using Hrms.Application.Queries.Recruitment;
using Hrms.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Recruitment pipeline, candidate interviews, attachments, and employee conversion endpoints.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("candidates")]
[Authorize]
[EnableRateLimiting("per-user")]
public class CandidatesController : ControllerBase
{
    private readonly ISender _mediator;

    public CandidatesController(ISender mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    [PermissionRequired("candidates.view")]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] CandidateStatus? status = null,
        [FromQuery] string? intendedBranchId = null,
        [FromQuery] string? intendedDepartmentId = null,
        [FromQuery] string? jobDefinitionId = null,
        [FromQuery] string? source = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Min(pageSize, 100);

        var result = await _mediator.Send(
            new GetCandidatesQuery(
                Page: page,
                PageSize: pageSize,
                Search: search,
                Status: status,
                IntendedBranchId: intendedBranchId,
                IntendedDepartmentId: intendedDepartmentId,
                JobDefinitionId: jobDefinitionId,
                Source: source,
                SortBy: sortBy,
                SortDirection: sortDirection
            ),
            ct
        );

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("{id}")]
    [PermissionRequired("candidates.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetCandidateByIdQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost]
    [PermissionRequired("candidates.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateCandidateRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new CreateCandidateCommand(
                FullName: request.FullName,
                Email: request.Email,
                Phone: request.Phone,
                JobDefinitionId: request.JobDefinitionId,
                AppliedJobTitle: request.AppliedJobTitle,
                JobGradeId: request.JobGradeId,
                IntendedBranchId: request.IntendedBranchId,
                IntendedDepartmentId: request.IntendedDepartmentId,
                ApplicationDate: request.ApplicationDate,
                Source: request.Source,
                Notes: request.Notes
            ),
            ct
        );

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

    [HttpPut("{id}")]
    [PermissionRequired("candidates.update")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateCandidateRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new UpdateCandidateCommand(
                Id: id,
                FullName: request.FullName,
                Email: request.Email,
                Phone: request.Phone,
                JobDefinitionId: request.JobDefinitionId,
                AppliedJobTitle: request.AppliedJobTitle,
                JobGradeId: request.JobGradeId,
                IntendedBranchId: request.IntendedBranchId,
                IntendedDepartmentId: request.IntendedDepartmentId,
                ApplicationDate: request.ApplicationDate,
                Source: request.Source,
                Notes: request.Notes,
                RowVersion: request.RowVersion
            ),
            ct
        );

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    [HttpDelete("{id}")]
    [PermissionRequired("candidates.delete")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new DeleteCandidateCommand(id), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    [HttpPatch("{id}/status")]
    [PermissionRequired("candidates.update")]
    public async Task<IActionResult> ChangeStatus(
        string id,
        [FromBody] ChangeCandidateStatusRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new ChangeCandidateStatusCommand(
                Id: id,
                Status: request.Status,
                DecisionReason: request.DecisionReason,
                Notes: request.Notes
            ),
            ct
        );

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/interviews")]
    [API.Filters.Resource("interviews")]
    [PermissionRequired("interviews.manage")]
    public async Task<IActionResult> ScheduleInterview(
        string id,
        [FromBody] ScheduleCandidateInterviewRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new ScheduleCandidateInterviewCommand(
                CandidateId: id,
                InterviewType: request.InterviewType,
                ScheduledStartUtc: request.ScheduledStartUtc,
                ScheduledEndUtc: request.ScheduledEndUtc,
                InterviewerStaffMemberId: request.InterviewerStaffMemberId,
                InterviewerName: request.InterviewerName,
                LocationOrLink: request.LocationOrLink,
                Notes: request.Notes
            ),
            ct
        );

        return result.IsSuccess ? StatusCode(201, result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPatch("{id}/interviews/{interviewId}/reschedule")]
    [API.Filters.Resource("interviews")]
    [PermissionRequired("interviews.manage")]
    public async Task<IActionResult> RescheduleInterview(
        string id,
        string interviewId,
        [FromBody] RescheduleCandidateInterviewRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new RescheduleCandidateInterviewCommand(
                CandidateId: id,
                InterviewId: interviewId,
                ScheduledStartUtc: request.ScheduledStartUtc,
                ScheduledEndUtc: request.ScheduledEndUtc,
                LocationOrLink: request.LocationOrLink,
                Notes: request.Notes,
                Reason: request.Reason
            ),
            ct
        );

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPatch("{id}/interviews/{interviewId}/cancel")]
    [API.Filters.Resource("interviews")]
    [PermissionRequired("interviews.manage")]
    public async Task<IActionResult> CancelInterview(
        string id,
        string interviewId,
        [FromBody] CancelCandidateInterviewRequest? request = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new CancelCandidateInterviewCommand(
                CandidateId: id,
                InterviewId: interviewId,
                Reason: request?.Reason
            ),
            ct
        );

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPatch("{id}/interviews/{interviewId}/evaluate")]
    [API.Filters.Resource("interviews")]
    [PermissionRequired("interviews.manage")]
    public async Task<IActionResult> EvaluateInterview(
        string id,
        string interviewId,
        [FromBody] EvaluateCandidateInterviewRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new EvaluateCandidateInterviewCommand(
                CandidateId: id,
                InterviewId: interviewId,
                Score: request.Score,
                Recommendation: request.Recommendation,
                EvaluationSummary: request.EvaluationSummary,
                Notes: request.Notes
            ),
            ct
        );

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/documents/upload")]
    [Consumes("multipart/form-data")]
    [PermissionRequired("candidates.update")]
    [RequestSizeLimit(11_000_000)] // 10 MB payload + multipart headers
    public async Task<IActionResult> UploadDocument(
        string id,
        IFormFile? file,
        [FromForm] CandidateDocumentType documentType = CandidateDocumentType.CV,
        [FromForm] string? title = null,
        [FromForm] string? notes = null,
        CancellationToken ct = default
    )
    {
        if (file == null || file.Length == 0)
        {
            return this.ErrorResult(
                Error.Validation("VALIDATION_FAILED", "Uploaded file is required.")
            );
        }

        await using var stream = file.OpenReadStream();
        var result = await _mediator.Send(
            new UploadCandidateDocumentCommand(
                CandidateId: id,
                FileStream: stream,
                FileName: file.FileName,
                FileSize: file.Length,
                ContentType: file.ContentType,
                DocumentType: documentType,
                Title: title,
                Notes: notes
            ),
            ct
        );

        return result.IsSuccess ? StatusCode(201, result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/documents/{documentId}/download-session")]
    [PermissionRequired("candidates.view")]
    public async Task<IActionResult> CreateDocumentDownloadSession(
        string id,
        string documentId,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new CreateCandidateDocumentDownloadSessionCommand(id, documentId),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("{id}/documents/{documentId}/download")]
    [PermissionRequired("candidates.view")]
    public async Task<IActionResult> DownloadDocument(
        string id,
        string documentId,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new GetCandidateDocumentFileQuery(id, documentId), ct);
        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return File(
            result.Value.Stream,
            result.Value.ContentType,
            result.Value.FileName,
            enableRangeProcessing: true
        );
    }

    [HttpDelete("{id}/documents/{documentId}")]
    [PermissionRequired("candidates.update")]
    public async Task<IActionResult> DeleteDocument(
        string id,
        string documentId,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new DeleteCandidateDocumentCommand(id, documentId), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/convert")]
    [PermissionRequired("candidates.convert")]
    public async Task<IActionResult> ConvertToEmployee(
        string id,
        [FromBody] ConvertCandidateToEmployeeRequest? request = null,
        CancellationToken ct = default
    )
    {
        request ??= new ConvertCandidateToEmployeeRequest();

        var result = await _mediator.Send(
            new ConvertCandidateToEmployeeCommand(
                CandidateId: id,
                EmployeeCode: request.EmployeeCode,
                FullName: request.FullName,
                FirstName: request.FirstName,
                LastName: request.LastName,
                Email: request.Email,
                Phone: request.Phone,
                JobTitle: request.JobTitle,
                HireDate: request.HireDate,
                HomeBranchId: request.HomeBranchId,
                PrimaryDepartmentId: request.PrimaryDepartmentId,
                AdditionalDepartmentIds: request.AdditionalDepartmentIds,
                JobDefinitionId: request.JobDefinitionId,
                JobGradeId: request.JobGradeId,
                DirectManagerId: request.DirectManagerId,
                ProbationStartDate: request.ProbationStartDate,
                ProbationEndDate: request.ProbationEndDate,
                IsActive: request.IsActive
            ),
            ct
        );

        return result.IsSuccess ? StatusCode(201, result.Value) : this.ErrorResult(result.Error);
    }
}
