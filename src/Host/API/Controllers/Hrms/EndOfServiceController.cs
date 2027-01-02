using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Hrms.Application.Commands.EndOfService;
using Hrms.Domain.Enums;
using Hrms.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/end-of-service")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("end-of-service")]
[Authorize]
[EnableRateLimiting("per-user")]
public class EndOfServiceController(
    ISender mediator,
    StatutoryAndBankExportService exportService,
    IIdEncryptionService idEncryption,
    ICurrentUser currentUser
) : ControllerBase
{
    [HttpGet]
    [PermissionRequired("end-of-service.view")]
    public async Task<IActionResult> List(
        [FromQuery] string? staffMemberId = null,
        [FromQuery] EndOfServiceStatus? status = null,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new ListEndOfServiceSettlementsQuery(staffMemberId, status), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("calculate")]
    [PermissionRequired("end-of-service.calculate")]
    public async Task<IActionResult> Calculate(
        [FromBody] CalculateEndOfServiceRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new CalculateEndOfServiceSettlementCommand(request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPut("{id}/clearance")]
    [PermissionRequired("end-of-service.calculate")]
    public async Task<IActionResult> UpdateClearance(
        string id,
        [FromBody] UpdateEndOfServiceClearanceRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new UpdateEndOfServiceClearanceCommand(id, request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/approve")]
    [PermissionRequired("end-of-service.approve")]
    public async Task<IActionResult> Approve(string id, CancellationToken ct = default)
    {
        var result = await mediator.Send(new ApproveEndOfServiceSettlementCommand(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/finalize")]
    [PermissionRequired("end-of-service.approve")]
    public async Task<IActionResult> Finalize(string id, CancellationToken ct = default)
    {
        var result = await mediator.Send(new FinalizeEndOfServiceSettlementCommand(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/cancel")]
    [PermissionRequired("end-of-service.approve")]
    public async Task<IActionResult> Cancel(string id, CancellationToken ct = default)
    {
        var result = await mediator.Send(new CancelEndOfServiceSettlementCommand(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("{id}/statement-pdf")]
    [PermissionRequired("end-of-service.view")]
    public async Task<IActionResult> StatementPdf(string id, CancellationToken ct = default)
    {
        if (!currentUser.TenantId.HasValue) return Forbid();
        var sid = idEncryption.TryDecrypt(id);
        if (!sid.HasValue) return BadRequest(new { error = "Invalid settlement ID." });
        var pdf = await exportService.ExportEndOfServiceStatementPdfAsync(sid.Value, currentUser.TenantId.Value, ct);
        return pdf is null ? NotFound() : File(pdf.Value.Bytes, pdf.Value.ContentType, pdf.Value.FileName);
    }

    [HttpGet("{id}/experience-certificate-pdf")]
    [PermissionRequired("end-of-service.view")]
    public async Task<IActionResult> ExperienceCertificatePdf(string id, CancellationToken ct = default)
    {
        if (!currentUser.TenantId.HasValue) return Forbid();
        var sid = idEncryption.TryDecrypt(id);
        if (!sid.HasValue) return BadRequest(new { error = "Invalid settlement ID." });
        var pdf = await exportService.ExportExperienceCertificatePdfAsync(sid.Value, currentUser.TenantId.Value, ct);
        return pdf is null ? NotFound() : File(pdf.Value.Bytes, pdf.Value.ContentType, pdf.Value.FileName);
    }
}
