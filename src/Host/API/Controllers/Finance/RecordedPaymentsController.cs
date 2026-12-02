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
/// Manual/external payment facts and their explicit allocations. This endpoint does not collect
/// card data, invoke a provider, or infer payment from a reservation lifecycle transition.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/finance/recorded-payments")]
[BelongsToModule("Finance")]
[API.Filters.Resource("finance.payments")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public sealed class RecordedPaymentsController : ControllerBase
{
    private readonly ISender _mediator;

    public RecordedPaymentsController(ISender mediator) => _mediator = mediator;

    [HttpGet]
    [PermissionRequired("finance.payments.view")]
    [ProducesResponseType(typeof(PagedResult<RecordedPaymentResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRecordedPayments(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? reservationId = null,
        [FromQuery] string? payerPartyId = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Min(pageSize, 100);
        var result = await _mediator.Send(
            new GetRecordedPaymentsQuery(
                page,
                Math.Clamp(pageSize, 1, 100),
                reservationId,
                payerPartyId,
                sortBy,
                sortDirection
            ),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("{id}")]
    [PermissionRequired("finance.payments.view")]
    [ProducesResponseType(typeof(RecordedPaymentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetRecordedPayment(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetRecordedPaymentByIdQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("{id}/timeline")]
    [PermissionRequired("finance.payments.view")]
    [ProducesResponseType(typeof(RecordedPaymentTimelineResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTimeline(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetRecordedPaymentTimelineQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost]
    [PermissionRequired("finance.payments.create")]
    [ProducesResponseType(typeof(RecordedPaymentResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RecordExternalPayment(
        [FromBody] RecordExternalPaymentRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new RecordExternalPaymentCommand(
                request.PayerPartyId,
                request.ReservationId,
                request.SchedulableResourceId,
                request.FacilityResourceProfileId,
                request.Method,
                request.CurrencyCode,
                request.Amount,
                request.ExternalReference,
                request.Reason
            ),
            ct
        );

        return result.IsSuccess
            ? this.ToIdempotentCreatedResult(
                $"/api/v1/finance/recorded-payments/{result.Value.Id}",
                result.Value,
                result.Value.WasIdempotentReplay
            )
            : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/allocations")]
    [API.Filters.Resource("finance.payment-allocations")]
    [PermissionRequired("finance.payment-allocations.update")]
    [ProducesResponseType(typeof(PaymentAllocationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AllocatePayment(
        string id,
        [FromBody] AllocatePaymentRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new AllocatePaymentCommand(id, request.InvoiceId, request.Amount),
            ct
        );
        return result.IsSuccess
            ? this.ToIdempotentOkResult(result.Value, result.Value.WasIdempotentReplay)
            : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/receipts")]
    [API.Filters.Resource("finance.receipts")]
    [PermissionRequired("finance.receipts.create")]
    [ProducesResponseType(typeof(PaymentReceiptResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> IssueReceipt(
        string id,
        [FromBody] IssuePaymentReceiptRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new IssuePaymentReceiptCommand(id, request.Notes), ct);
        return result.IsSuccess
            ? this.ToIdempotentCreatedResult(
                $"/api/v1/finance/recorded-payments/{id}/receipts/{result.Value.Id}",
                result.Value,
                result.Value.WasIdempotentReplay
            )
            : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/refunds")]
    [API.Filters.Resource("finance.refunds")]
    [PermissionRequired("finance.refunds.approve")]
    [ProducesResponseType(typeof(PaymentRefundResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RefundPayment(
        string id,
        [FromBody] RefundPaymentRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new RefundPaymentCommand(
                id,
                request.InvoiceId,
                request.Amount,
                request.Reason,
                request.ExternalReference
            ),
            ct
        );
        return result.IsSuccess
            ? this.ToIdempotentCreatedResult(
                $"/api/v1/finance/recorded-payments/{id}/refunds/{result.Value.Id}",
                result.Value,
                result.Value.WasIdempotentReplay
            )
            : this.ErrorResult(result.Error);
    }
}
