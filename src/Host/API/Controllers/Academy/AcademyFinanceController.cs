using System.Text;
using Academy.Application.Queries;
using API.Extensions;
using API.Filters;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.DataExchange;
using Core.Infrastructure.Architecture;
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
[Resource("academy-enrollments")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public sealed class AcademyFinanceController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;

    public AcademyFinanceController(
        ISender mediator,
        IIdEncryptionService idEncryption,
        IRestrictedFieldsResolver restrictedFieldsResolver
    )
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    /// <summary>
    /// Gets paged Academy fees and receivables with currency-specific totals,
    /// Finance invoice status reconciliation, and overdue aging.
    /// </summary>
    [HttpGet("fees-receivables")]
    [PermissionRequired("academy-enrollments.view")]
    [ProducesResponseType(typeof(AcademyFeesReceivablesWireResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetFeesReceivables(
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? branchId = null,
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? programId = null,
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? offeringId = null,
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? payerPartyId = null,
        [FromQuery] string? billingStatus = null,
        [FromQuery] bool? overdueOnly = null,
        [FromQuery] string? currencyCode = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default
    )
    {
        var clampedPage = Math.Max(1, page);
        var clampedSize = Math.Clamp(pageSize, 1, 100);

        var query = new GetAcademyFeesReceivablesQuery(
            branchId,
            programId,
            offeringId,
            payerPartyId,
            billingStatus,
            overdueOnly,
            currencyCode,
            clampedPage,
            clampedSize
        );

        var result = await _mediator.Send(query, ct);
        return result.IsSuccess
            ? Ok(AcademyWireMapping.MapFeesReceivables(_idEncryption, result.Value))
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Governed CSV export of Academy Fees and Receivables.
    /// Enforces tenant/branch PBAC boundaries, field-level security redaction, CSV formula neutralization,
    /// encrypted enrollment IDs, and UTF-8 BOM encoding.
    /// </summary>
    [HttpGet("fees-receivables/export")]
    [PermissionRequired("academy-enrollments.view")]
    [EnableRateLimiting("export-heavy")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ExportFeesReceivablesCsv(
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? branchId = null,
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? programId = null,
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? offeringId = null,
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? payerPartyId = null,
        [FromQuery] string? billingStatus = null,
        [FromQuery] bool? overdueOnly = null,
        [FromQuery] string? currencyCode = null,
        CancellationToken ct = default
    )
    {
        var query = new GetAcademyFeesReceivablesQuery(
            branchId,
            programId,
            offeringId,
            payerPartyId,
            billingStatus,
            overdueOnly,
            currencyCode,
            Page: 1,
            PageSize: 100
        );

        var result = await _mediator.Send(query, ct);
        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        var enrollmentRestricted = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "academy-enrollments",
            ct
        );
        var athleteRestricted = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "academy-athletes",
            ct
        );
        var restricted = new HashSet<string>(
            enrollmentRestricted,
            StringComparer.OrdinalIgnoreCase
        );
        restricted.UnionWith(athleteRestricted);
        bool IsRestricted(string field) => restricted.Contains(field);

        var sb = new StringBuilder();
        sb.Append('\uFEFF');
        sb.AppendLine(
            "EnrollmentId,AthleteNameEn,AthleteNameAr,Program,Offering,EnrollmentDate,EnrollmentStatus,BillingStatus,QuoteAmount,Currency,InvoiceReference,TotalInvoiced,PaidAmount,OutstandingAmount,IssuedAt,DueAt,IsOverdue,DaysOverdue"
        );

        var hideQuote = IsRestricted("quoteAmount") || IsRestricted("priceAmount");
        var hideTotals =
            IsRestricted("totalInvoicedAmount")
            || IsRestricted("paidAmount")
            || IsRestricted("outstandingAmount");
        var hideAthleteEn =
            IsRestricted("athleteNameEn")
            || IsRestricted("firstNameEn")
            || IsRestricted("lastNameEn");
        var hideAthleteAr =
            IsRestricted("athleteNameAr")
            || IsRestricted("firstNameAr")
            || IsRestricted("lastNameAr");
        var hideInvoiceRef = IsRestricted("financeInvoiceReference");

        foreach (var item in result.Value.Items)
        {
            sb.Append(SanitizeForCsv(_idEncryption.Encrypt(item.EnrollmentId))).Append(',');
            sb.Append(
                    SanitizeForCsv(
                        hideAthleteEn ? "[REDACTED]" : (item.AthleteNameEn ?? string.Empty)
                    )
                )
                .Append(',');
            sb.Append(
                    SanitizeForCsv(
                        hideAthleteAr ? "[REDACTED]" : (item.AthleteNameAr ?? string.Empty)
                    )
                )
                .Append(',');
            sb.Append(SanitizeForCsv(item.ProgramNameEn)).Append(',');
            sb.Append(SanitizeForCsv(item.OfferingNameEn)).Append(',');
            sb.Append(SanitizeForCsv(item.EnrollmentDate.ToString("yyyy-MM-dd"))).Append(',');
            sb.Append(SanitizeForCsv(IsRestricted("status") ? "[REDACTED]" : item.EnrollmentStatus))
                .Append(',');
            sb.Append(
                    SanitizeForCsv(
                        IsRestricted("billingStatus") ? "[REDACTED]" : item.BillingStatus
                    )
                )
                .Append(',');
            sb.Append(SanitizeForCsv(hideQuote ? "[REDACTED]" : item.QuoteAmount.ToString("F2")))
                .Append(',');
            sb.Append(SanitizeForCsv(item.PriceCurrency)).Append(',');
            sb.Append(
                    SanitizeForCsv(
                        hideInvoiceRef ? "[REDACTED]" : (item.FinanceInvoiceReference ?? "Unbilled")
                    )
                )
                .Append(',');
            sb.Append(
                    SanitizeForCsv(
                        hideTotals ? "[REDACTED]" : item.TotalInvoicedAmount.ToString("F2")
                    )
                )
                .Append(',');
            sb.Append(SanitizeForCsv(hideTotals ? "[REDACTED]" : item.PaidAmount.ToString("F2")))
                .Append(',');
            sb.Append(
                    SanitizeForCsv(
                        hideTotals ? "[REDACTED]" : item.OutstandingAmount.ToString("F2")
                    )
                )
                .Append(',');
            sb.Append(SanitizeForCsv(item.IssuedAtUtc?.ToString("yyyy-MM-dd") ?? string.Empty))
                .Append(',');
            sb.Append(SanitizeForCsv(item.DueAtUtc?.ToString("yyyy-MM-dd") ?? string.Empty))
                .Append(',');
            sb.Append(item.IsOverdue ? "Yes" : "No").Append(',');
            sb.Append(item.DaysOverdue);
            sb.AppendLine();
        }

        HttpContext.Items[FieldLevelSecurityKeys.SelfEnforced] = true;
        var bytes = Encoding.UTF8.GetBytes(sb.ToString());
        var fileName = $"academy_fees_receivables_{DateTime.UtcNow:yyyyMMdd_HHmmss}.csv";
        return File(bytes, "text/csv; charset=utf-8", fileName);
    }

    private static string SanitizeForCsv(string value)
    {
        if (string.IsNullOrEmpty(value))
            return "\"\"";
        var cleaned = CsvFormulaGuard.StripBidiControls(value);
        var sanitized = CsvFormulaGuard.Neutralize(cleaned).Replace("\"", "\"\"");
        return $"\"{sanitized}\"";
    }
}
