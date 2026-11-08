using System.Text;
using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Academy.Application.DTOs;
using Academy.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Academy Finance integration controller (A7).
/// Provides operational fees, receivables, settlement status, and overdue tracking
/// sourced truthfully from the Finance module.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/academy/finance")]
[BelongsToModule("Academy")]
[Authorize]
[EnableRateLimiting("per-user")]
public sealed class AcademyFinanceController : ControllerBase
{
    private readonly ISender _mediator;

    public AcademyFinanceController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Gets paged Academy fees and receivables with currency-specific totals,
    /// Finance invoice status reconciliation, and overdue aging.
    /// </summary>
    [HttpGet("fees-receivables")]
    [PermissionRequired("academy-enrollments.view")]
    [ProducesResponseType(typeof(AcademyFeesReceivablesResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetFeesReceivables(
        [FromQuery] Guid? branchId = null,
        [FromQuery] Guid? programId = null,
        [FromQuery] Guid? offeringId = null,
        [FromQuery] Guid? payerPartyId = null,
        [FromQuery] string? billingStatus = null,
        [FromQuery] bool? overdueOnly = null,
        [FromQuery] string? currencyCode = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default)
    {
        var query = new GetAcademyFeesReceivablesQuery(
            branchId,
            programId,
            offeringId,
            payerPartyId,
            billingStatus,
            overdueOnly,
            currencyCode,
            page,
            pageSize
        );

        var result = await _mediator.Send(query, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Governed CSV export of Academy Fees and Receivables.
    /// Enforces the same tenant/branch PBAC boundaries, escapes formula-leading characters,
    /// and formats Arabic strings with UTF-8 BOM.
    /// </summary>
    [HttpGet("fees-receivables/export")]
    [PermissionRequired("academy-enrollments.view")]
    [Produces("text/csv")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ExportFeesReceivablesCsv(
        [FromQuery] Guid? branchId = null,
        [FromQuery] Guid? programId = null,
        [FromQuery] Guid? offeringId = null,
        [FromQuery] Guid? payerPartyId = null,
        [FromQuery] string? billingStatus = null,
        [FromQuery] bool? overdueOnly = null,
        [FromQuery] string? currencyCode = null,
        CancellationToken ct = default)
    {
        // Enforce max bounded limit of 1000 items to prevent unconstrained memory exhaustion
        var query = new GetAcademyFeesReceivablesQuery(
            branchId,
            programId,
            offeringId,
            payerPartyId,
            billingStatus,
            overdueOnly,
            currencyCode,
            Page: 1,
            PageSize: 1000
        );

        var result = await _mediator.Send(query, ct);
        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        var sb = new StringBuilder();
        // UTF-8 BOM for Excel Arabic / International compatibility
        sb.Append('\uFEFF');

        // Header row
        sb.AppendLine("EnrollmentId,AthleteNameEn,AthleteNameAr,Program,Offering,EnrollmentDate,EnrollmentStatus,BillingStatus,QuoteAmount,Currency,InvoiceReference,TotalInvoiced,PaidAmount,OutstandingAmount,IssuedAt,DueAt,IsOverdue,DaysOverdue");

        foreach (var item in result.Value.Items)
        {
            sb.Append(SanitizeForCsv(item.EnrollmentId.ToString())).Append(',');
            sb.Append(SanitizeForCsv(item.AthleteNameEn ?? string.Empty)).Append(',');
            sb.Append(SanitizeForCsv(item.AthleteNameAr ?? string.Empty)).Append(',');
            sb.Append(SanitizeForCsv(item.ProgramNameEn)).Append(',');
            sb.Append(SanitizeForCsv(item.OfferingNameEn)).Append(',');
            sb.Append(SanitizeForCsv(item.EnrollmentDate.ToString("yyyy-MM-dd"))).Append(',');
            sb.Append(SanitizeForCsv(item.EnrollmentStatus)).Append(',');
            sb.Append(SanitizeForCsv(item.BillingStatus)).Append(',');
            sb.Append(item.QuoteAmount.ToString("F2")).Append(',');
            sb.Append(SanitizeForCsv(item.PriceCurrency)).Append(',');
            sb.Append(SanitizeForCsv(item.FinanceInvoiceReference ?? "Unbilled")).Append(',');
            sb.Append(item.TotalInvoicedAmount.ToString("F2")).Append(',');
            sb.Append(item.PaidAmount.ToString("F2")).Append(',');
            sb.Append(item.OutstandingAmount.ToString("F2")).Append(',');
            sb.Append(SanitizeForCsv(item.IssuedAtUtc?.ToString("yyyy-MM-dd") ?? string.Empty)).Append(',');
            sb.Append(SanitizeForCsv(item.DueAtUtc?.ToString("yyyy-MM-dd") ?? string.Empty)).Append(',');
            sb.Append(item.IsOverdue ? "Yes" : "No").Append(',');
            sb.Append(item.DaysOverdue);
            sb.AppendLine();
        }

        var bytes = Encoding.UTF8.GetBytes(sb.ToString());
        var fileName = $"academy_fees_receivables_{DateTime.UtcNow:yyyyMMdd_HHmmss}.csv";
        return File(bytes, "text/csv; charset=utf-8", fileName);
    }

    /// <summary>
    /// Escapes CSV injection characters (=, +, -, @, tab, carriage return) to prevent client spreadsheet RCE.
    /// </summary>
    private static string SanitizeForCsv(string value)
    {
        if (string.IsNullOrEmpty(value)) return "\"\"";

        var sanitized = value;
        if (sanitized.StartsWith('=') || sanitized.StartsWith('+') ||
            sanitized.StartsWith('-') || sanitized.StartsWith('@') ||
            sanitized.StartsWith('\t') || sanitized.StartsWith('\r'))
        {
            sanitized = "'" + sanitized;
        }

        sanitized = sanitized.Replace("\"", "\"\"");
        return $"\"{sanitized}\"";
    }
}
