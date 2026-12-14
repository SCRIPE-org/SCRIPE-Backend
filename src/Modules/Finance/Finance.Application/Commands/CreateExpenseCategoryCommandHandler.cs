using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Finance.Application.Abstractions;
using Finance.Application.Authorization;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finance.Application.Commands;

/// <summary>Creates a legal-entity scoped operating expense category.</summary>
public sealed class CreateExpenseCategoryCommandHandler
    : IRequestHandler<CreateExpenseCategoryCommand, Result<string>>
{
    private readonly IExpenseCategoryRepository _categories;
    private readonly IAccountingAccountRepository _accounts;
    private readonly IIdEncryptionService _ids;
    private readonly IFinanceUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly ILegalEntityReader _legalEntities;
    private readonly FinanceOperationalScopeGuard _scope;

    public CreateExpenseCategoryCommandHandler(
        IExpenseCategoryRepository categories,
        IAccountingAccountRepository accounts,
        IIdEncryptionService ids,
        IFinanceUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        ILegalEntityReader legalEntities,
        FinanceOperationalScopeGuard scope
    )
    {
        _categories = categories;
        _accounts = accounts;
        _ids = ids;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _legalEntities = legalEntities;
        _scope = scope;
    }

    public async Task<Result<string>> Handle(
        CreateExpenseCategoryCommand request,
        CancellationToken ct
    )
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(
            _currentUser,
            "finance.expense-categories.manage",
            _l
        );
        if (!tenant.IsSuccess)
            return tenant.Error;
        if (!await _scope.HasTenantWideScopeAsync(tenant.Value, ct))
            return Error.Forbidden(ErrorCodes.Forbidden, _l["finance.permissionDenied"]);

        var legalId = _ids.TryDecrypt(request.LegalEntityId ?? string.Empty);
        if (!legalId.HasValue || legalId == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.accountLegalIdInvalid"]);

        var legalEntity = await _legalEntities.GetByIdAsync(tenant.Value, legalId.Value, ct);
        if (!legalEntity.IsSuccess || !legalEntity.Value.IsActive)
            return Error.NotFound(ErrorCodes.NotFound, _l["finance.accountLegalEntityInvalid"]);

        var validated = await ExpenseCategoryCommandSupport.ValidateCategoryFieldsAsync(
            _accounts,
            _categories,
            _ids,
            _l,
            tenant.Value,
            legalId.Value,
            selfCategoryId: null,
            request.Code,
            request.NameEn,
            request.NameAr,
            request.Description,
            request.ParentCategoryId,
            request.DefaultExpenseAccountId,
            ct
        );
        if (!validated.IsSuccess)
            return validated.Error;

        var code = request.Code.Trim().ToUpperInvariant();
        if (await _categories.ExistsByCodeAsync(tenant.Value, legalId.Value, code, null, ct))
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.expenseCategoryCodeConflict"]);

        var category = new ExpenseCategory
        {
            Id = Guid.NewGuid(),
            TenantId = tenant.Value,
            LegalEntityId = legalId.Value,
            Code = code,
            NameEn = request.NameEn.Trim(),
            NameAr = request.NameAr.Trim(),
            Description = FinanceHandlerSupport.NormalizeOptional(request.Description, 500),
            ParentCategoryId = validated.Value.ParentId,
            DefaultExpenseAccountId = validated.Value.AccountId,
            IsActive = request.IsActive,
        };

        await _categories.AddAsync(category, ct);
        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
            when (_unitOfWork.IsUniqueConstraintViolation(ex, FinanceUniqueConstraint.ExpenseCategoryCode))
        {
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.expenseCategoryCodeConflict"]);
        }

        return Result<string>.Success(_ids.Encrypt(category.Id));
    }
}
