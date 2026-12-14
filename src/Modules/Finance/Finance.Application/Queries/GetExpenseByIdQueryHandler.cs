using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Authorization;
using Finance.Application.Commands;
using Finance.Application.DTOs;
using Finance.Domain.Interfaces;

namespace Finance.Application.Queries;

/// <summary>Returns full operating expense detail including lines, attachments, and audit trail.</summary>
public sealed class GetExpenseByIdQueryHandler
    : IRequestHandler<GetExpenseByIdQuery, Result<ExpenseDetailResponse>>
{
    private readonly IExpenseRepository _expenses;
    private readonly IExpenseCategoryRepository _categories;
    private readonly IAccountingAccountRepository _accounts;
    private readonly IIdEncryptionService _ids;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly FinanceOperationalScopeGuard _scope;

    public GetExpenseByIdQueryHandler(
        IExpenseRepository expenses,
        IExpenseCategoryRepository categories,
        IAccountingAccountRepository accounts,
        IIdEncryptionService ids,
        ILocalizer localizer,
        ICurrentUser currentUser,
        FinanceOperationalScopeGuard scope
    )
    {
        _expenses = expenses;
        _categories = categories;
        _accounts = accounts;
        _ids = ids;
        _l = localizer;
        _currentUser = currentUser;
        _scope = scope;
    }

    public async Task<Result<ExpenseDetailResponse>> Handle(
        GetExpenseByIdQuery request,
        CancellationToken ct
    )
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(_currentUser, "finance.expenses.view", _l);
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

        var lines = await _expenses.GetLinesAsync(tenant.Value, expense.Id, ct);
        var attachments = await _expenses.GetAttachmentsAsync(tenant.Value, expense.Id, ct);
        var history = await _expenses.GetHistoryAsync(tenant.Value, expense.Id, ct);

        var catIds = lines
            .Where(l => l.CategoryId.HasValue)
            .Select(l => l.CategoryId!.Value)
            .Append(expense.CategoryId)
            .Distinct()
            .ToArray();
        var catMap = (await _categories.GetByIdsAsync(tenant.Value, catIds, ct)).ToDictionary(x => x.Id);

        var accIds = lines.Select(l => l.ExpenseAccountId).ToList();
        if (expense.SettlementAccountId.HasValue)
            accIds.Add(expense.SettlementAccountId.Value);
        if (expense.TaxAccountId.HasValue)
            accIds.Add(expense.TaxAccountId.Value);
        var accMap = (await _accounts.GetByIdsAsync(tenant.Value, accIds.Distinct().ToArray(), ct))
            .ToDictionary(x => x.Id);

        catMap.TryGetValue(expense.CategoryId, out var headerCat);
        var settlementAcc = expense.SettlementAccountId.HasValue && accMap.TryGetValue(expense.SettlementAccountId.Value, out var sa) ? sa : null;
        var taxAcc = expense.TaxAccountId.HasValue && accMap.TryGetValue(expense.TaxAccountId.Value, out var ta) ? ta : null;

        var lineResponses = lines.Select(l =>
        {
            var lc = l.CategoryId.HasValue && catMap.TryGetValue(l.CategoryId.Value, out var foundCat) ? foundCat : null;
            accMap.TryGetValue(l.ExpenseAccountId, out var la);
            return new ExpenseLineResponse(
                _ids.Encrypt(l.Id),
                l.LineNumber,
                l.CategoryId.HasValue ? _ids.Encrypt(l.CategoryId.Value) : null,
                lc?.NameEn,
                lc?.NameAr,
                _ids.Encrypt(l.ExpenseAccountId),
                la?.Code ?? string.Empty,
                la?.NameEn ?? string.Empty,
                la?.NameAr ?? string.Empty,
                l.Description,
                l.Amount,
                l.BranchId.HasValue ? _ids.Encrypt(l.BranchId.Value) : null,
                l.DepartmentId.HasValue ? _ids.Encrypt(l.DepartmentId.Value) : null
            );
        }).ToList();

        var attachmentResponses = attachments.Select(a =>
            new ExpenseAttachmentResponse(
                _ids.Encrypt(a.Id),
                a.Title,
                a.FileName,
                a.ContentType,
                a.FileSize,
                a.Notes,
                a.CreatedAt
            )
        ).ToList();

        var historyResponses = history.Select(h =>
            new ExpenseHistoryResponse(
                _ids.Encrypt(h.Id),
                h.Action,
                h.FromStatus,
                h.ToStatus,
                h.ActorUserId.HasValue ? _ids.Encrypt(h.ActorUserId.Value) : null,
                h.ActorDisplayName,
                h.Notes,
                h.MetadataJson,
                h.OccurredAtUtc
            )
        ).ToList();

        return Result<ExpenseDetailResponse>.Success(
            new ExpenseDetailResponse(
                _ids.Encrypt(expense.Id),
                _ids.Encrypt(expense.LegalEntityId),
                expense.ExpenseNumber,
                expense.ExpenseDate,
                expense.Description,
                _ids.Encrypt(expense.CategoryId),
                headerCat?.Code ?? string.Empty,
                headerCat?.NameEn ?? string.Empty,
                headerCat?.NameAr ?? string.Empty,
                expense.PayeeName,
                expense.ReferenceNumber,
                expense.CurrencyCode,
                expense.SubtotalAmount,
                expense.TaxAmount,
                expense.TotalAmount,
                expense.Status,
                expense.PaymentMode,
                expense.PaymentStatus,
                expense.SettlementAccountId.HasValue ? _ids.Encrypt(expense.SettlementAccountId.Value) : null,
                settlementAcc?.Code,
                settlementAcc?.NameEn,
                settlementAcc?.NameAr,
                expense.TaxAccountId.HasValue ? _ids.Encrypt(expense.TaxAccountId.Value) : null,
                taxAcc?.Code,
                taxAcc?.NameEn,
                taxAcc?.NameAr,
                expense.BranchId.HasValue ? _ids.Encrypt(expense.BranchId.Value) : null,
                expense.DepartmentId.HasValue ? _ids.Encrypt(expense.DepartmentId.Value) : null,
                expense.AccountingPeriodId.HasValue ? _ids.Encrypt(expense.AccountingPeriodId.Value) : null,
                expense.JournalEntryId.HasValue ? _ids.Encrypt(expense.JournalEntryId.Value) : null,
                expense.JournalEntryNumber,
                expense.ReversalJournalEntryId.HasValue ? _ids.Encrypt(expense.ReversalJournalEntryId.Value) : null,
                expense.SubmittedAt,
                expense.SubmittedBy.HasValue ? _ids.Encrypt(expense.SubmittedBy.Value) : null,
                expense.ApprovedAt,
                expense.ApprovedBy.HasValue ? _ids.Encrypt(expense.ApprovedBy.Value) : null,
                expense.RejectedAt,
                expense.RejectedBy.HasValue ? _ids.Encrypt(expense.RejectedBy.Value) : null,
                expense.RejectionReason,
                expense.PostedAt,
                expense.PostedBy.HasValue ? _ids.Encrypt(expense.PostedBy.Value) : null,
                expense.CancelledAt,
                expense.CancelledBy.HasValue ? _ids.Encrypt(expense.CancelledBy.Value) : null,
                expense.CancellationReason,
                expense.CreatedAt,
                expense.CreatedBy.HasValue ? _ids.Encrypt(expense.CreatedBy.Value) : null,
                expense.ModifiedAt,
                expense.ModifiedBy.HasValue ? _ids.Encrypt(expense.ModifiedBy.Value) : null,
                expense.Version,
                lineResponses,
                attachmentResponses,
                historyResponses
            )
        );
    }
}
