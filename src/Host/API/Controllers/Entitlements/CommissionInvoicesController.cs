using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands.Commissions.RetryCommissionInvoiceCharge;
using Entitlements.Application.Commands.Commissions.WaiveCommissionInvoice;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Commissions.GetCommissionInvoices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Controller for viewing and managing commission invoices.
/// Tenant users can view their own, super users can view all and manage (waive/retry).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/commission-invoices")]
[BelongsToModule("Entitlements")]
[API.Filters.Resource("commissions")]
[Authorize]
[EnableRateLimiting("per-user")]
public class CommissionInvoicesController : ControllerBase
{
    private readonly ISender _mediator;

    public CommissionInvoicesController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of commission invoices.
    /// If user is TenantUser, tenantId is forced to their own context (handled via query or context).
    /// </summary>
    [HttpGet]
    [PermissionRequired("commissions.view")]
    [ProducesResponseType(typeof(PagedResult<CommissionInvoiceResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetInvoices(
        [FromQuery] string? tenantId = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? status = null,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Min(pageSize, 100);
        page = Math.Max(page, 1);

        if (fromDate.HasValue && toDate.HasValue && (toDate.Value - fromDate.Value).TotalDays > 366)
            return this.BadRequestError("Date range must not exceed 1 year.");

        var result = await _mediator.Send(
            new GetCommissionInvoicesQuery(tenantId, page, pageSize, status, fromDate, toDate),
            ct
        );

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Retry auto-charge for a failed or pending commission invoice.
    /// User only.
    /// </summary>
    [HttpPost("{id}/retry-charge")]
    [OperationalUserOnly]
    [PermissionRequired("commissions.manage")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RetryCharge(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new RetryCommissionInvoiceChargeCommand(id), ct);

        return result.IsSuccess
            ? Ok(new { message = "Invoice marked for retry." })
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Waive a commission invoice and all associated ledger entries.
    /// User only.
    /// </summary>
    [HttpPost("{id}/waive")]
    [OperationalUserOnly]
    [PermissionRequired("commissions.waive")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> WaiveInvoice(
        string id,
        [FromBody] WaiveInvoiceRequest request,
        CancellationToken ct = default
    )
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Reason))
            return this.BadRequestError("Reason is required to waive an invoice.");

        var result = await _mediator.Send(
            new WaiveCommissionInvoiceCommand(id, request.Reason),
            ct
        );

        return result.IsSuccess
            ? Ok(new { message = "Invoice waived successfully." })
            : this.ErrorResult(result.Error);
    }
}

/// <summary>
/// Represents the WaiveInvoiceRequest type.
/// </summary>
public record WaiveInvoiceRequest(string Reason);
