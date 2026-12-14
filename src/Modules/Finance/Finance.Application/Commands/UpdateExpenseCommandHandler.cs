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

/// <summary>Updates an editable draft operating expense and replaces its allocation lines.</summary>
public sealed class UpdateExpenseCommandHandler : IRequestHandler<UpdateExpenseCommand, Result>
{
    private readonly IExpenseRepository _expenses;
    private readonly IExpenseCategoryRepository _categories;
    private readonly IAccountingAccountRepository _accounts;
    private readonly IIdEncryptionService _ids;
    private readonly IFinanceUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly IBranchReader? _branches;
    private readonly IDepartmentReader? _departments;

    public UpdateExpenseCommandHandler(
        IExpenseRepository expenses,
        IExpenseCategoryRepository categories,
        IAccountingAccountRepository accounts,
        IIdEncryptionService ids,
        IFinanceUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        FinanceOperationalScopeGuard scope,
        IBranchReader? branches = null,
        IDepartmentReader? departments = null
    )
    {
        _expenses = expenses;
        _categories = categories;
        _accounts = accounts;
        _ids = ids;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _scope = scope;
        _branches = branches;
        _departments = departments;
    }

    public async Task<Result> Handle(UpdateExpenseCommand request, CancellationToken ct)
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(
            _currentUser,
            "finance.expenses.update",
            _l
        );
        if (!tenant.IsSuccess)
            return tenant.Error;

        var id = _ids.TryDecrypt(request.Id ?? string.Empty);
        if (!id.HasValue || id == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.invalidId"]);

        var entity = await _expenses.GetByIdAsync(id.Value, ct);
        if (entity is null || entity.TenantId != tenant.Value || entity.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l["entity.notFound", _l["entities.expense"]]);

        var existingScope = await _scope.EnsureCanAccessScopeAsync(
            tenant.Value,
            entity.BranchId,
            siteId: null,
            entity.DepartmentId,
            facilityResourceProfileId: null,
            schedulableResourceId: null,
            ct
        );
        if (!existingScope.IsSuccess)
            return existingScope.Error;

        if (!entity.CanEdit)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.expenseImmutable"]);

        if (request.RowVersion > 0 && request.RowVersion != entity.Version)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.expenseChanged"]);

        var validated = await ExpenseSupport.ValidateAndBuildAsync(
            _categories,
            _accounts,
            _branches,
            _departments,
            _ids,
            _l,
            tenant.Value,
            entity.LegalEntityId,
            entity.Id,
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
            ct
        );
        if (!validated.IsSuccess)
            return validated.Error;

        var targetScope = await _scope.EnsureCanAccessScopeAsync(
            tenant.Value,
            validated.Value.BranchId,
            siteId: null,
            validated.Value.DepartmentId,
            facilityResourceProfileId: null,
            schedulableResourceId: null,
            ct
        );
        if (!targetScope.IsSuccess)
            return targetScope.Error;

        entity.ExpenseDate = request.ExpenseDate;
        entity.Description = request.Description.Trim();
        entity.CategoryId = validated.Value.CategoryId;
        entity.PayeeName = FinanceHandlerSupport.NormalizeOptional(request.PayeeName, 200);
        entity.ReferenceNumber = FinanceHandlerSupport.NormalizeOptional(request.ReferenceNumber, 120);
        entity.CurrencyCode = request.CurrencyCode.Trim().ToUpperInvariant();
        entity.SubtotalAmount = validated.Value.SubtotalAmount;
        entity.TaxAmount = request.TaxAmount;
        entity.TotalAmount = validated.Value.TotalAmount;
        entity.PaymentMode = request.PaymentMode;
        entity.SettlementAccountId = validated.Value.SettlementAccountId;
        entity.TaxAccountId = validated.Value.TaxAccountId;
        entity.BranchId = validated.Value.BranchId;
        entity.DepartmentId = validated.Value.DepartmentId;
        entity.Version++;

        _expenses.Update(entity);
        await _expenses.ReplaceLinesAsync(tenant.Value, entity.Id, validated.Value.Lines, ct);
        await _expenses.AddHistoryAsync(
            new ExpenseHistory
            {
                Id = Guid.NewGuid(),
                TenantId = tenant.Value,
                ExpenseId = entity.Id,
                LegalEntityId = entity.LegalEntityId,
                Action = "Updated",
                FromStatus = ExpenseStatus.Draft,
                ToStatus = ExpenseStatus.Draft,
                ActorUserId = _currentUser.Id,
                ActorDisplayName = _currentUser.Username ?? _currentUser.Id?.ToString(),
                OccurredAtUtc = DateTime.UtcNow,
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
