using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Finance.Application.Abstractions;
using Finance.Application.Authorization;
using Finance.Domain.Entities;
using Finance.Domain.Expenses;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finance.Application.Commands;

/// <summary>Handles Submit, Approve, and Reject lifecycle transitions for operating expenses.</summary>
public sealed class ExpenseLifecycleCommandHandlers
    : IRequestHandler<SubmitExpenseCommand, Result>,
        IRequestHandler<ApproveExpenseCommand, Result>,
        IRequestHandler<RejectExpenseCommand, Result>
{
    private readonly IExpenseRepository _expenses;
    private readonly IIdEncryptionService _ids;
    private readonly IFinanceUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly FinanceOperationalScopeGuard _scope;

    public ExpenseLifecycleCommandHandlers(
        IExpenseRepository expenses,
        IIdEncryptionService ids,
        IFinanceUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        FinanceOperationalScopeGuard scope
    )
    {
        _expenses = expenses;
        _ids = ids;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _scope = scope;
    }

    public async Task<Result> Handle(SubmitExpenseCommand request, CancellationToken ct)
    {
        var load = await LoadAuthorizedExpenseAsync(request.Id, "finance.expenses.submit", request.RowVersion, ct);
        if (!load.IsSuccess)
            return load.Error;

        var entity = load.Value;
        if (!entity.CanSubmit)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.expenseCannotSubmit"]);

        var lines = await _expenses.GetLinesAsync(entity.TenantId!.Value, entity.Id, ct);
        if (lines.Count == 0 || entity.TotalAmount <= 0m)
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.expenseInvalidFields"]);

        var utcNow = DateTime.UtcNow;
        var prev = entity.Status;
        entity.Status = ExpenseStatus.Submitted;
        entity.SubmittedAt = utcNow;
        entity.SubmittedBy = _currentUser.Id;
        entity.Version++;
        _expenses.Update(entity);

        await _expenses.AddHistoryAsync(
            new ExpenseHistory
            {
                Id = Guid.NewGuid(),
                TenantId = entity.TenantId,
                ExpenseId = entity.Id,
                LegalEntityId = entity.LegalEntityId,
                Action = "Submitted",
                FromStatus = prev,
                ToStatus = ExpenseStatus.Submitted,
                ActorUserId = _currentUser.Id,
                ActorDisplayName = _currentUser.Username ?? _currentUser.Id?.ToString(),
                Notes = FinanceHandlerSupport.NormalizeOptional(request.Notes, 500),
                OccurredAtUtc = utcNow,
            },
            ct
        );

        return await CommitAsync(ct);
    }

    public async Task<Result> Handle(ApproveExpenseCommand request, CancellationToken ct)
    {
        var load = await LoadAuthorizedExpenseAsync(request.Id, "finance.expenses.approve", request.RowVersion, ct);
        if (!load.IsSuccess)
            return load.Error;

        var entity = load.Value;
        if (!entity.CanApproveOrReject)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.expenseCannotApprove"]);

        var utcNow = DateTime.UtcNow;
        var prev = entity.Status;
        entity.Status = ExpenseStatus.Approved;
        entity.ApprovedAt = utcNow;
        entity.ApprovedBy = _currentUser.Id;
        entity.Version++;
        _expenses.Update(entity);

        await _expenses.AddHistoryAsync(
            new ExpenseHistory
            {
                Id = Guid.NewGuid(),
                TenantId = entity.TenantId,
                ExpenseId = entity.Id,
                LegalEntityId = entity.LegalEntityId,
                Action = "Approved",
                FromStatus = prev,
                ToStatus = ExpenseStatus.Approved,
                ActorUserId = _currentUser.Id,
                ActorDisplayName = _currentUser.Username ?? _currentUser.Id?.ToString(),
                Notes = FinanceHandlerSupport.NormalizeOptional(request.Notes, 500),
                OccurredAtUtc = utcNow,
            },
            ct
        );

        return await CommitAsync(ct);
    }

    public async Task<Result> Handle(RejectExpenseCommand request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length > 500)
            return Error.Validation(ErrorCodes.Required, _l["finance.expenseReasonRequired"]);

        var load = await LoadAuthorizedExpenseAsync(request.Id, "finance.expenses.reject", request.RowVersion, ct);
        if (!load.IsSuccess)
            return load.Error;

        var entity = load.Value;
        if (!entity.CanApproveOrReject)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.expenseCannotReject"]);

        var utcNow = DateTime.UtcNow;
        var prev = entity.Status;
        var reason = request.Reason.Trim();
        entity.Status = ExpenseStatus.Rejected;
        entity.RejectedAt = utcNow;
        entity.RejectedBy = _currentUser.Id;
        entity.RejectionReason = reason;
        entity.Version++;
        _expenses.Update(entity);

        await _expenses.AddHistoryAsync(
            new ExpenseHistory
            {
                Id = Guid.NewGuid(),
                TenantId = entity.TenantId,
                ExpenseId = entity.Id,
                LegalEntityId = entity.LegalEntityId,
                Action = "Rejected",
                FromStatus = prev,
                ToStatus = ExpenseStatus.Rejected,
                ActorUserId = _currentUser.Id,
                ActorDisplayName = _currentUser.Username ?? _currentUser.Id?.ToString(),
                Notes = reason,
                OccurredAtUtc = utcNow,
            },
            ct
        );

        return await CommitAsync(ct);
    }

    private async Task<Result<Expense>> LoadAuthorizedExpenseAsync(
        string? rawId,
        string permission,
        long? rowVersion,
        CancellationToken ct
    )
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(_currentUser, permission, _l);
        if (!tenant.IsSuccess)
            return tenant.Error;

        var id = _ids.TryDecrypt(rawId ?? string.Empty);
        if (!id.HasValue || id == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.invalidId"]);

        var entity = await _expenses.GetByIdAsync(id.Value, ct);
        if (entity is null || entity.TenantId != tenant.Value || entity.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l["entity.notFound", _l["entities.expense"]]);

        var scopeCheck = await _scope.EnsureCanAccessScopeAsync(
            tenant.Value,
            entity.BranchId,
            siteId: null,
            entity.DepartmentId,
            facilityResourceProfileId: null,
            schedulableResourceId: null,
            ct
        );
        if (!scopeCheck.IsSuccess)
            return scopeCheck.Error;

        if (rowVersion.HasValue && rowVersion.Value > 0 && rowVersion.Value != entity.Version)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.expenseChanged"]);

        return entity;
    }

    private async Task<Result> CommitAsync(CancellationToken ct)
    {
        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.expenseChanged"]);
        }
    }
}
