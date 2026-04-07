using Asp.Versioning;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Invoice management — platform and tenant invoice endpoints.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/invoices")]
[BelongsToModule("Entitlements")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class InvoicesController : ControllerBase
{
    private readonly IMediator _mediator;

    public InvoicesController(IMediator mediator) => _mediator = mediator;

    /// <summary>Get paginated invoices.</summary>
    [HttpGet]
    [PermissionRequired("invoices.view")]
    [ProducesResponseType(typeof(PagedResult<InvoiceListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetInvoices(
        [FromQuery] string? tenantId = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? status = null,
        [FromQuery] string? scope = null,
        CancellationToken ct = default)
    {
        pageSize = Math.Min(pageSize, 100);
        var result = await _mediator.Send(
            new GetInvoicesQuery(tenantId, page, pageSize, status, scope), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Get invoice detail by ID.</summary>
    [HttpGet("{id}")]
    [PermissionRequired("invoices.view")]
    [ProducesResponseType(typeof(InvoiceResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetInvoice(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetInvoiceByIdQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    /// <summary>Mark an invoice as paid (manual payment recording).</summary>
    [HttpPost("{id}/pay")]
    [PermissionRequired("invoices.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MarkPaid(
        string id,
        [FromBody] MarkInvoicePaidRequest request,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(
            new MarkInvoicePaidCommand(id, request.PaidAmount, request.PaymentReference), ct);
        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Void an unpaid invoice.</summary>
    [HttpPost("{id}/void")]
    [PermissionRequired("invoices.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> VoidInvoice(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new VoidInvoiceCommand(id), ct);
        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }
}

/// <summary>DTO for manual payment recording.</summary>
public record MarkInvoicePaidRequest(decimal PaidAmount, string? PaymentReference);
