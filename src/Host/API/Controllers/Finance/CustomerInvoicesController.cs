using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Finance.Application.Commands;
using Finance.Application.DTOs;
using Finance.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Finance-owned customer receivables with operational scope filtering and cross-branch
/// redaction support.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/finance/customer-invoices")]
[BelongsToModule("Finance")]
[API.Filters.Resource("finance.receivables")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class CustomerInvoicesController : ControllerBase
{
    private readonly ISender _mediator;

    public CustomerInvoicesController(ISender mediator) => _mediator = mediator;

    [HttpGet]
    [PermissionRequired("finance.receivables.view")]
    [ProducesResponseType(
        typeof(PagedResult<CustomerInvoiceListResponse>),
        StatusCodes.Status200OK
    )]
    public async Task<IActionResult> GetCustomerInvoices(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? reservationId = null,
        [FromQuery] string? payerContactId = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        [FromQuery] string? branchId = null,
        [FromQuery] string? siteId = null,
        [FromQuery] string? departmentId = null,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Clamp(pageSize, 1, 100);
        var result = await _mediator.Send(
            new GetCustomerInvoicesQuery(
                page,
                pageSize,
                reservationId,
                payerContactId,
                sortBy,
                sortDirection,
                branchId,
                siteId,
                departmentId
            ),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("{id}")]
    [PermissionRequired("finance.receivables.view")]
    [ProducesResponseType(typeof(CustomerInvoiceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCustomerInvoice(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetCustomerInvoiceByIdQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost]
    [PermissionRequired("finance.receivables.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> IssueCustomerInvoice(
        [FromBody] IssueCustomerInvoiceRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new IssueCustomerInvoiceCommand(
                request.CustomerContactId,
                request.PayerContactId,
                request.ReservationId,
                request.PriceSnapshotId,
                request.SchedulableResourceId,
                request.FacilityResourceProfileId,
                request.CurrencyCode,
                request.DueAtUtc,
                request.Source,
                request.SourceReference,
                request.Lines,
                ScopeLevel: request.ScopeLevel,
                BranchId: request.BranchId,
                SiteId: request.SiteId,
                DepartmentId: request.DepartmentId,
                SourceEntityTypeKey: request.SourceEntityTypeKey,
                SourceEntityId: request.SourceEntityId
            ),
            ct
        );

        return this.ToIdempotentCreatedResult(
            result,
            result.IsSuccess ? $"/api/v1/finance/customer-invoices/{result.Value}" : string.Empty,
            result.IsSuccess ? new { id = result.Value } : null
        );
    }
}
