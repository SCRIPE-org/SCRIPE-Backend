using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Finance.Application.Abstractions;
using Finance.Application.Authorization;
using Finance.Domain.Accounting;
using Finance.Domain.Entities;
using Finance.Domain.Expenses;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finance.Application.Commands;

/// <summary>Atomically posts approved expenses to General Ledger and reverses/cancels posted expenses.</summary>
public sealed partial class PostAndCancelExpenseCommandHandlers
    : IRequestHandler<PostExpenseCommand, Result<string>>,
        IRequestHandler<CancelExpenseCommand, Result>
{
    private const string SourceModuleName = "Finance.Expenses";
    private const string ReversalSourceModuleName = "Finance.Expenses.Reversal";

    private readonly IExpenseRepository _expenses;
    private readonly IJournalEntryRepository _journals;
    private readonly IAccountingPeriodRepository _periods;
    private readonly IAccountingAccountRepository _accounts;
    private readonly IIdEncryptionService _ids;
    private readonly IFinanceUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly FinanceOperationalScopeGuard _scope;

    public PostAndCancelExpenseCommandHandlers(
        IExpenseRepository expenses,
        IJournalEntryRepository journals,
        IAccountingPeriodRepository periods,
        IAccountingAccountRepository accounts,
        IIdEncryptionService ids,
        IFinanceUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        FinanceOperationalScopeGuard scope
    )
    {
        _expenses = expenses;
        _journals = journals;
        _periods = periods;
        _accounts = accounts;
        _ids = ids;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _scope = scope;
    }

    public async Task<Result<string>> Handle(PostExpenseCommand request, CancellationToken ct)
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(_currentUser, "finance.expenses.post", _l);
        if (!tenant.IsSuccess)
            return tenant.Error;

        var id = _ids.TryDecrypt(request.Id ?? string.Empty);
        if (!id.HasValue || id == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.invalidId"]);

        var expense = await _expenses.GetByIdAsync(id.Value, ct);
        if (expense is null || expense.TenantId != tenant.Value || expense.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l["entity.notFound", _l["entities.expense"]]);

        var scopeCheck = await _scope.EnsureCanAccessScopeAsync(
            tenant.Value, expense.BranchId, null, expense.DepartmentId, null, null, ct
        );
        if (!scopeCheck.IsSuccess)
            return scopeCheck.Error;

        if (!expense.CanPost)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.expenseCannotPost"]);

        if (request.RowVersion.HasValue && request.RowVersion.Value > 0 && request.RowVersion.Value != expense.Version)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.expenseChanged"]);

        if (await _journals.ExistsPostedBySourceAsync(tenant.Value, expense.LegalEntityId, SourceModuleName, expense.ExpenseNumber, null, ct))
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.expenseAlreadyPosted"]);

        var periodRes = await ResolveOpenPeriodAsync(tenant.Value, expense.LegalEntityId, expense.ExpenseDate, request.AccountingPeriodId, ct);
        if (!periodRes.IsSuccess)
            return periodRes.Error;
        var period = periodRes.Value;

        var settlementAccountId = await ResolvePostSettlementAccountAsync(tenant.Value, expense, request.SettlementAccountId, ct);
        if (!settlementAccountId.IsSuccess)
            return settlementAccountId.Error;

        var lines = await _expenses.GetLinesAsync(tenant.Value, expense.Id, ct);
        if (lines.Count == 0 || lines.Sum(x => x.Amount) != expense.SubtotalAmount)
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.expenseInvalidFields"]);

        var built = await BuildBalancedJournalAsync(tenant.Value, expense, period, settlementAccountId.Value, lines, ct);
        if (!built.IsSuccess)
            return built.Error;

        var (entry, journalLines) = built.Value;
        await _journals.AddAsync(entry, ct);
        await _journals.ReplaceLinesAsync(tenant.Value, entry.Id, journalLines, ct);

        var utcNow = DateTime.UtcNow;
        var paymentStatus = expense.PaymentMode == ExpensePaymentMode.PaidImmediately
            ? ExpensePaymentStatus.Paid
            : ExpensePaymentStatus.Outstanding;

        expense.Status = ExpenseStatus.Posted;
        expense.PaymentStatus = paymentStatus;
        expense.SettlementAccountId = settlementAccountId.Value;
        expense.AccountingPeriodId = period.Id;
        expense.JournalEntryId = entry.Id;
        expense.JournalEntryNumber = entry.EntryNumber;
        expense.PostedAt = utcNow;
        expense.PostedBy = _currentUser.Id;
        expense.Version++;
        _expenses.Update(expense);

        await _expenses.AddHistoryAsync(
            new ExpenseHistory
            {
                Id = Guid.NewGuid(),
                TenantId = tenant.Value,
                ExpenseId = expense.Id,
                LegalEntityId = expense.LegalEntityId,
                Action = "Posted",
                FromStatus = ExpenseStatus.Approved,
                ToStatus = ExpenseStatus.Posted,
                ActorUserId = _currentUser.Id,
                ActorDisplayName = _currentUser.Username ?? _currentUser.Id?.ToString(),
                MetadataJson = JsonSerializer.Serialize(new
                {
                    journalEntryId = _ids.Encrypt(entry.Id),
                    journalEntryNumber = entry.EntryNumber,
                    totalAmount = expense.TotalAmount,
                    currencyCode = expense.CurrencyCode,
                    paymentStatus = paymentStatus.ToString(),
                }),
                OccurredAtUtc = utcNow,
            },
            ct
        );

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.expenseChanged"]);
        }
        catch (DbUpdateException ex)
            when (_unitOfWork.IsUniqueConstraintViolation(ex, FinanceUniqueConstraint.JournalEntryNumber))
        {
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.expenseAlreadyPosted"]);
        }

        return Result<string>.Success(_ids.Encrypt(entry.Id));
    }

    public async Task<Result> Handle(CancelExpenseCommand request, CancellationToken ct)
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(_currentUser, "finance.expenses.cancel", _l);
        if (!tenant.IsSuccess)
            return tenant.Error;

        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length > 500)
            return Error.Validation(ErrorCodes.Required, _l["finance.expenseReasonRequired"]);

        var id = _ids.TryDecrypt(request.Id ?? string.Empty);
        if (!id.HasValue || id == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.invalidId"]);

        var expense = await _expenses.GetByIdAsync(id.Value, ct);
        if (expense is null || expense.TenantId != tenant.Value || expense.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l["entity.notFound", _l["entities.expense"]]);

        var scopeCheck = await _scope.EnsureCanAccessScopeAsync(
            tenant.Value, expense.BranchId, null, expense.DepartmentId, null, null, ct
        );
        if (!scopeCheck.IsSuccess)
            return scopeCheck.Error;

        if (!expense.CanCancel)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.expenseCannotCancel"]);

        if (request.RowVersion.HasValue && request.RowVersion.Value > 0 && request.RowVersion.Value != expense.Version)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.expenseChanged"]);

        var utcNow = DateTime.UtcNow;
        var reason = request.Reason.Trim();
        var previousStatus = expense.Status;
        string? metadataJson = null;
        string actionName = "Cancelled";

        if (expense.Status == ExpenseStatus.Posted && expense.JournalEntryId.HasValue)
        {
            var reversalRes = await BuildAndAttachReversalJournalAsync(tenant.Value, expense, reason, request.ReversalPeriodId, request.ReversalDate, utcNow, ct);
            if (!reversalRes.IsSuccess)
                return reversalRes.Error;

            expense.ReversalJournalEntryId = reversalRes.Value.Id;
            actionName = "Reversed";
            metadataJson = JsonSerializer.Serialize(new
            {
                reversalJournalEntryId = _ids.Encrypt(reversalRes.Value.Id),
                reversalJournalEntryNumber = reversalRes.Value.EntryNumber,
            });
        }

        expense.Status = ExpenseStatus.Cancelled;
        expense.CancellationReason = reason;
        expense.CancelledAt = utcNow;
        expense.CancelledBy = _currentUser.Id;
        expense.Version++;
        _expenses.Update(expense);

        await _expenses.AddHistoryAsync(
            new ExpenseHistory
            {
                Id = Guid.NewGuid(),
                TenantId = tenant.Value,
                ExpenseId = expense.Id,
                LegalEntityId = expense.LegalEntityId,
                Action = actionName,
                FromStatus = previousStatus,
                ToStatus = ExpenseStatus.Cancelled,
                ActorUserId = _currentUser.Id,
                ActorDisplayName = _currentUser.Username ?? _currentUser.Id?.ToString(),
                Notes = reason,
                MetadataJson = metadataJson,
                OccurredAtUtc = utcNow,
            },
            ct
        );

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.expenseChanged"]);
        }

        return Result.Success();
    }
}
