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
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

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
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class AcademyFinanceController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;

    public AcademyFinanceController(ISender mediator, IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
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
            Guid? payerContactId = null,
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
            payerContactId,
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
    /// Governed export of Academy Fees and Receivables across all pages.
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
            Guid? payerContactId = null,
        [FromQuery] string? billingStatus = null,
        [FromQuery] bool? overdueOnly = null,
        [FromQuery] string? currencyCode = null,
        [FromQuery] string? format = null,
        [FromQuery] string? locale = null,
        CancellationToken ct = default
    )
    {
        var docFormat = format?.Trim().ToLowerInvariant() switch
        {
            "pdf" => CoreDocumentFormat.Pdf,
            "xlsx" => CoreDocumentFormat.Xlsx,
            _ => CoreDocumentFormat.Csv,
        };

        var query = new ExportAcademyFeesReceivablesQuery(
            BranchId: branchId,
            ProgramId: programId,
            OfferingId: offeringId,
            PayerContactId: payerContactId,
            BillingStatus: billingStatus,
            OverdueOnly: overdueOnly,
            CurrencyCode: currencyCode,
            Locale: string.IsNullOrWhiteSpace(locale) ? "en" : locale,
            Format: docFormat
        );

        var result = await _mediator.Send(query, ct);
        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        HttpContext.Items[FieldLevelSecurityKeys.SelfEnforced] = true;
        Response.Headers.XContentTypeOptions = "nosniff";
        var export = result.Value;
        return File(export.Content, export.ContentType, export.FileName);
    }
}
