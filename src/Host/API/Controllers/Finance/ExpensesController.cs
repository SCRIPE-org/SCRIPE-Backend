using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Finance.Application.Commands;
using Finance.Application.DTOs;
using Finance.Application.Queries;
using Finance.Domain.Expenses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>Company operating expenses, approval workflow, receipt attachments, and accounting postings.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/finance/expenses")]
[BelongsToModule("Finance")]
[API.Filters.Resource("finance.expenses")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public sealed class ExpensesController : ControllerBase
{
    private readonly ISender _mediator;

    public ExpensesController(ISender mediator) => _mediator = mediator;

    [HttpGet]
    [PermissionRequired("finance.expenses.view")]
    [ProducesResponseType(typeof(PagedResult<ExpenseListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] string legalEntityId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] ExpenseStatus? status = null,
        [FromQuery] ExpensePaymentStatus? paymentStatus = null,
        [FromQuery] string? categoryId = null,
        [FromQuery] string? branchId = null,
        [FromQuery] string? departmentId = null,
        [FromQuery] DateOnly? dateFrom = null,
        [FromQuery] DateOnly? dateTo = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Max(1, pageSize);
        pageSize = Math.Min(pageSize, 100);

        var result = await _mediator.Send(
            new GetExpensesQuery(
                legalEntityId,
                page,
                pageSize,
                search,
                status,
                paymentStatus,
                categoryId,
                branchId,
                departmentId,
                dateFrom,
                dateTo,
                sortBy,
                sortDirection
            ),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("{id}")]
    [PermissionRequired("finance.expenses.view")]
    [ProducesResponseType(typeof(ExpenseDetailResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetExpenseByIdQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost]
    [PermissionRequired("finance.expenses.create")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(
        [FromBody] CreateExpenseRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new CreateExpenseCommand(
                request.LegalEntityId,
                request.ExpenseDate,
                request.Description,
                request.CategoryId,
                request.PayeeName,
                request.ReferenceNumber,
                request.CurrencyCode,
                request.TaxAmount,
                request.PaymentMode,
                request.SettlementAccountId,
                request.TaxAccountId,
                request.BranchId,
                request.DepartmentId,
                request.Lines
            ),
            ct
        );
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value }, new { id = result.Value })
            : this.ErrorResult(result.Error);
    }

    [HttpPut("{id}")]
    [PermissionRequired("finance.expenses.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateExpenseRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new UpdateExpenseCommand(
                id,
                request.ExpenseDate,
                request.Description,
                request.CategoryId,
                request.PayeeName,
                request.ReferenceNumber,
                request.CurrencyCode,
                request.TaxAmount,
                request.PaymentMode,
                request.SettlementAccountId,
                request.TaxAccountId,
                request.BranchId,
                request.DepartmentId,
                request.Lines,
                request.RowVersion
            ),
            ct
        );
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/submit")]
    [PermissionRequired("finance.expenses.submit")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Submit(
        string id,
        [FromBody] ExpenseLifecycleActionRequest? request = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new SubmitExpenseCommand(id, request?.Notes, request?.RowVersion), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/approve")]
    [PermissionRequired("finance.expenses.approve")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Approve(
        string id,
        [FromBody] ExpenseLifecycleActionRequest? request = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new ApproveExpenseCommand(id, request?.Notes, request?.RowVersion), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/reject")]
    [PermissionRequired("finance.expenses.reject")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Reject(
        string id,
        [FromBody] RejectExpenseRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new RejectExpenseCommand(id, request.Reason, request.RowVersion), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/post")]
    [PermissionRequired("finance.expenses.post")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Post(
        string id,
        [FromBody] PostExpenseRequest? request = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new PostExpenseCommand(id, request?.AccountingPeriodId, request?.SettlementAccountId, request?.RowVersion, request?.IdempotencyKey),
            ct
        );
        return result.IsSuccess ? Ok(new { journalEntryId = result.Value }) : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/cancel")]
    [PermissionRequired("finance.expenses.cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Cancel(
        string id,
        [FromBody] CancelExpenseRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new CancelExpenseCommand(id, request.Reason, request.ReversalPeriodId, request.ReversalDate, request.RowVersion),
            ct
        );
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/attachments")]
    [PermissionRequired("finance.expenses.update")]
    [RequestSizeLimit(11_000_000)]
    [ProducesResponseType(typeof(ExpenseAttachmentResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> UploadAttachment(
        string id,
        [FromForm] IFormFile? file,
        [FromForm] string? title = null,
        [FromForm] string? notes = null,
        CancellationToken ct = default
    )
    {
        if (file is null || file.Length == 0)
            return this.ErrorResult(Error.Validation(ErrorCodes.Required, "Uploaded file is required."));

        await using var stream = file.OpenReadStream();
        var result = await _mediator.Send(
            new UploadExpenseAttachmentCommand(id, stream, file.FileName, file.Length, file.ContentType, title, notes),
            ct
        );
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("{id}/attachments/{attachmentId}/download")]
    [PermissionRequired("finance.expenses.view")]
    public async Task<IActionResult> DownloadAttachment(
        string id,
        string attachmentId,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new GetExpenseAttachmentFileQuery(id, attachmentId), ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return File(result.Value.Stream, result.Value.ContentType, result.Value.FileName, enableRangeProcessing: true);
    }

    [HttpDelete("{id}/attachments/{attachmentId}")]
    [PermissionRequired("finance.expenses.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteAttachment(
        string id,
        string attachmentId,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new DeleteExpenseAttachmentCommand(id, attachmentId), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
