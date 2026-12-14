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

/// <summary>Creates a draft operating expense with auto-generated number, lines, and history.</summary>
public sealed class CreateExpenseCommandHandler : IRequestHandler<CreateExpenseCommand, Result<string>>
{
    private readonly IExpenseRepository _expenses;
    private readonly IExpenseCategoryRepository _categories;
    private readonly IAccountingAccountRepository _accounts;
    private readonly IIdEncryptionService _ids;
    private readonly IFinanceUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly ILegalEntityReader _legalEntities;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly IBranchReader? _branches;
    private readonly IDepartmentReader? _departments;

    public CreateExpenseCommandHandler(
        IExpenseRepository expenses,
        IExpenseCategoryRepository categories,
        IAccountingAccountRepository accounts,
        IIdEncryptionService ids,
        IFinanceUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        ILegalEntityReader legalEntities,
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
        _legalEntities = legalEntities;
        _scope = scope;
        _branches = branches;
        _departments = departments;
    }

    public async Task<Result<string>> Handle(CreateExpenseCommand request, CancellationToken ct)
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(
            _currentUser,
            "finance.expenses.create",
            _l
        );
        if (!tenant.IsSuccess)
            return tenant.Error;

        var legalId = _ids.TryDecrypt(request.LegalEntityId ?? string.Empty);
        if (!legalId.HasValue || legalId == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.accountLegalIdInvalid"]);

        var legalEntity = await _legalEntities.GetByIdAsync(tenant.Value, legalId.Value, ct);
        if (!legalEntity.IsSuccess || !legalEntity.Value.IsActive)
            return Error.NotFound(ErrorCodes.NotFound, _l["finance.accountLegalEntityInvalid"]);

        var expenseId = Guid.NewGuid();
        var validated = await ExpenseSupport.ValidateAndBuildAsync(
            _categories,
            _accounts,
            _branches,
            _departments,
            _ids,
            _l,
            tenant.Value,
            legalId.Value,
            expenseId,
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

        var scopeCheck = await _scope.EnsureCanAccessScopeAsync(
            tenant.Value,
            validated.Value.BranchId,
            siteId: null,
            validated.Value.DepartmentId,
            facilityResourceProfileId: null,
            schedulableResourceId: null,
            ct
        );
        if (!scopeCheck.IsSuccess)
            return scopeCheck.Error;

        var expenseNumber = await _expenses.GenerateNextNumberAsync(
            tenant.Value,
            legalId.Value,
            request.ExpenseDate.Year,
            ct
        );

        var expense = new Expense
        {
            Id = expenseId,
            TenantId = tenant.Value,
            LegalEntityId = legalId.Value,
            BranchId = validated.Value.BranchId,
            DepartmentId = validated.Value.DepartmentId,
            ExpenseNumber = expenseNumber,
            ExpenseDate = request.ExpenseDate,
            Description = request.Description.Trim(),
            CategoryId = validated.Value.CategoryId,
            PayeeName = FinanceHandlerSupport.NormalizeOptional(request.PayeeName, 200),
            ReferenceNumber = FinanceHandlerSupport.NormalizeOptional(request.ReferenceNumber, 120),
            CurrencyCode = request.CurrencyCode.Trim().ToUpperInvariant(),
            SubtotalAmount = validated.Value.SubtotalAmount,
            TaxAmount = request.TaxAmount,
            TotalAmount = validated.Value.TotalAmount,
            Status = ExpenseStatus.Draft,
            PaymentMode = request.PaymentMode,
            PaymentStatus = ExpensePaymentStatus.Pending,
            SettlementAccountId = validated.Value.SettlementAccountId,
            TaxAccountId = validated.Value.TaxAccountId,
        };

        await _expenses.AddAsync(expense, ct);
        await _expenses.ReplaceLinesAsync(tenant.Value, expense.Id, validated.Value.Lines, ct);
        await _expenses.AddHistoryAsync(
            new ExpenseHistory
            {
                Id = Guid.NewGuid(),
                TenantId = tenant.Value,
                ExpenseId = expense.Id,
                LegalEntityId = legalId.Value,
                Action = "Created",
                FromStatus = null,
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
        catch (DbUpdateException ex)
            when (_unitOfWork.IsUniqueConstraintViolation(ex, FinanceUniqueConstraint.ExpenseNumber))
        {
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.expenseNumberConflict"]);
        }

        return Result<string>.Success(_ids.Encrypt(expense.Id));
    }
}
