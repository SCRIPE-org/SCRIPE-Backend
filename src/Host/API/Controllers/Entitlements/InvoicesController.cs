using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands.Billing.SendInvoiceEmail;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Billing.GetInvoiceById;
using Entitlements.Application.Queries.Billing.GetInvoicePdf;
using Entitlements.Application.Queries.Billing.GetInvoices;
using Entitlements.Application.Queries.Commissions.GetTransactionsByTenant;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Invoice and payment transaction management — part of the Entitlements module.
/// Provides read-only access to billing history for users and super users.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Entitlements")]
[API.Filters.Resource("invoices")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public class InvoicesController : ControllerBase
{
    private readonly ISender _mediator;

    public InvoicesController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of invoices.
    /// Super users can omit tenantId to view all invoices across all tenants.
    /// </summary>
    [HttpGet]
    [PermissionRequired("invoices.view")]
    [ProducesResponseType(typeof(PagedResult<InvoiceListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetInvoices(
        [FromQuery] string? tenantId = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? status = null,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Min(pageSize, 100);

        var result = await _mediator.Send(
            new GetInvoicesQuery(tenantId, page, pageSize, status),
            ct
        );

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get full invoice detail with line items and payment transactions.
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("invoices.view")]
    [ProducesResponseType(typeof(InvoiceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetInvoice(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetInvoiceByIdQuery(id), ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get paginated payment transactions for a specific tenant.
    /// </summary>
    [HttpGet("transactions")]
    [API.Filters.Resource("transactions")]
    [PermissionRequired("transactions.view")]
    [ProducesResponseType(typeof(PagedResult<PaymentTransactionResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTransactions(
        [FromQuery] string tenantId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Min(pageSize, 100);

        var result = await _mediator.Send(
            new GetTransactionsByTenantQuery(tenantId, page, pageSize),
            ct
        );

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Download an invoice as a PDF file (server-side generated).
    /// </summary>
    [HttpGet("{id}/pdf")]
    [PermissionRequired("invoices.view")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DownloadPdf(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetInvoicePdfQuery(id), ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        HttpContext.Items[FieldLevelSecurityKeys.SelfEnforced] = true;
        return File(result.Value, "application/pdf", $"invoice-{id}.pdf");
    }

    /// <summary>
    /// Send (or re-send) an invoice email to the tenant user with PDF attachment.
    /// </summary>
    [HttpPost("{id}/send-email")]
    [PermissionRequired("invoices.manage")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SendInvoiceEmail(
        string id,
        [FromBody] SendInvoiceEmailRequest? request = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new SendInvoiceEmailCommand(id, request?.OverrideEmail),
            ct
        );

        return result.IsSuccess
            ? Ok(new { message = "Invoice email sent successfully." })
            : this.ErrorResult(result.Error);
    }
}

/// <summary>Optional request body for send-email endpoint.</summary>
/// <summary>
/// Represents the SendInvoiceEmailRequest type.
/// </summary>
public record SendInvoiceEmailRequest(string? OverrideEmail = null);
