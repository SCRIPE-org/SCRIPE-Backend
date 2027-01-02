using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Hrms.Application.Commands.BankFiles;
using Hrms.Application.DTOs;
using Hrms.Application.Queries.BankFiles;
using Hrms.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/payroll-bank-files")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("payroll-bank-files")]
[Authorize]
[EnableRateLimiting("per-user")]
public class PayrollBankFilesController(
    ISender mediator,
    StatutoryAndBankExportService exportService,
    IIdEncryptionService idEncryption,
    ICurrentUser currentUser
) : ControllerBase
{
    [HttpGet("preview")]
    [PermissionRequired("payroll-bank-files.view")]
    public async Task<IActionResult> Preview(
        [FromQuery] string payrollRunId,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new PreviewPayrollBankPaymentFileQuery(payrollRunId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("batches")]
    [PermissionRequired("payroll-bank-files.view")]
    public async Task<IActionResult> ListBatches(CancellationToken ct = default)
    {
        var result = await mediator.Send(new GetPayrollBankPaymentBatchesQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("batches/{id}")]
    [PermissionRequired("payroll-bank-files.view")]
    public async Task<IActionResult> GetBatchById(string id, CancellationToken ct = default)
    {
        var result = await mediator.Send(new GetPayrollBankPaymentBatchByIdQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("generate")]
    [PermissionRequired("payroll-bank-files.export")]
    public async Task<IActionResult> Generate(
        [FromBody] GenerateBankPaymentBatchRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new GeneratePayrollBankPaymentBatchCommand(request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("batches/{id}/download")]
    [PermissionRequired("payroll-bank-files.export")]
    public async Task<IActionResult> Download(
        string id,
        [FromQuery] string format = "csv",
        CancellationToken ct = default
    )
    {
        if (!currentUser.TenantId.HasValue) return Forbid();
        var batchId = idEncryption.TryDecrypt(id);
        if (!batchId.HasValue) return BadRequest(new { error = "Invalid batch ID." });
        var exported = await exportService.ExportBankPaymentBatchAsync(
            batchId.Value,
            currentUser.TenantId.Value,
            format,
            ct
        );
        if (exported is null) return NotFound();
        return File(exported.Value.Bytes, exported.Value.ContentType, exported.Value.FileName);
    }

    [HttpPost("batches/{id}/void")]
    [PermissionRequired("payroll-bank-files.export")]
    public async Task<IActionResult> Void(
        string id,
        [FromBody] VoidBankPaymentBatchRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(
            new VoidPayrollBankPaymentBatchCommand(id, request),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
