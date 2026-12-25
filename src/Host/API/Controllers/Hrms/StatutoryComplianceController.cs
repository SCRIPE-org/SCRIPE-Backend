using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Hrms.Application.Queries.Statutory;
using Hrms.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/statutory-compliance")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("statutory-compliance")]
[Authorize]
[EnableRateLimiting("per-user")]
public class StatutoryComplianceController(ISender mediator) : ControllerBase
{
    [HttpGet("social-insurance")]
    [PermissionRequired("statutory-compliance.view")]
    public async Task<IActionResult> GetSocialInsurance(
        [FromQuery] string payrollRunId,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new GetSocialInsuranceReportQuery(payrollRunId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("social-insurance/export")]
    [PermissionRequired("statutory-compliance.export")]
    public async Task<IActionResult> ExportSocialInsurance(
        [FromQuery] string payrollRunId,
        [FromQuery] string format = "csv",
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new GetSocialInsuranceReportQuery(payrollRunId), ct);
        if (result.IsFailure) return this.ErrorResult(result.Error);
        var (bytes, contentType, fileName) = StatutoryAndBankExportService.ExportSocialInsurance(result.Value, format);
        return File(bytes, contentType, fileName);
    }

    [HttpGet("income-tax")]
    [PermissionRequired("statutory-compliance.view")]
    public async Task<IActionResult> GetIncomeTax(
        [FromQuery] string payrollRunId,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new GetIncomeTaxReportQuery(payrollRunId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("income-tax/export")]
    [PermissionRequired("statutory-compliance.export")]
    public async Task<IActionResult> ExportIncomeTax(
        [FromQuery] string payrollRunId,
        [FromQuery] string format = "csv",
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new GetIncomeTaxReportQuery(payrollRunId), ct);
        if (result.IsFailure) return this.ErrorResult(result.Error);
        var (bytes, contentType, fileName) = StatutoryAndBankExportService.ExportIncomeTax(result.Value, format);
        return File(bytes, contentType, fileName);
    }

    [HttpGet("nosi-form2")]
    [PermissionRequired("statutory-compliance.view")]
    public async Task<IActionResult> GetNosiForm2(
        [FromQuery] int year,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new GetNosiForm2ReportQuery(year), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("nosi-form2/export")]
    [PermissionRequired("statutory-compliance.export")]
    public async Task<IActionResult> ExportNosiForm2(
        [FromQuery] int year,
        [FromQuery] string format = "csv",
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new GetNosiForm2ReportQuery(year), ct);
        if (result.IsFailure) return this.ErrorResult(result.Error);
        var (bytes, contentType, fileName) = StatutoryAndBankExportService.ExportNosiForm2(result.Value, format);
        return File(bytes, contentType, fileName);
    }

    [HttpGet("eta-quarterly")]
    [PermissionRequired("statutory-compliance.view")]
    public async Task<IActionResult> GetEtaQuarterly(
        [FromQuery] int year,
        [FromQuery] int quarter,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new GetEtaQuarterlyReportQuery(year, quarter), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("eta-quarterly/export")]
    [PermissionRequired("statutory-compliance.export")]
    public async Task<IActionResult> ExportEtaQuarterly(
        [FromQuery] int year,
        [FromQuery] int quarter,
        [FromQuery] string format = "csv",
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new GetEtaQuarterlyReportQuery(year, quarter), ct);
        if (result.IsFailure) return this.ErrorResult(result.Error);
        var (bytes, contentType, fileName) = StatutoryAndBankExportService.ExportEtaQuarterly(result.Value, format);
        return File(bytes, contentType, fileName);
    }
}
