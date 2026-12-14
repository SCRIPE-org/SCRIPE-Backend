using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Finance.Application.Abstractions;
using Finance.Application.Authorization;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finance.Application.Commands;

/// <summary>Updates an operating expense category and toggles its active state.</summary>
public sealed class UpdateExpenseCategoryCommandHandler
    : IRequestHandler<UpdateExpenseCategoryCommand, Result>,
        IRequestHandler<ToggleExpenseCategoryStatusCommand, Result>
{
    private readonly IExpenseCategoryRepository _categories;
    private readonly IAccountingAccountRepository _accounts;
    private readonly IIdEncryptionService _ids;
    private readonly IFinanceUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly ILegalEntityReader _legalEntities;
    private readonly FinanceOperationalScopeGuard _scope;

    public UpdateExpenseCategoryCommandHandler(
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

    public async Task<Result> Handle(UpdateExpenseCategoryCommand request, CancellationToken ct)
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

        var id = _ids.TryDecrypt(request.Id ?? string.Empty);
        if (!id.HasValue || id == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.invalidId"]);

        var entity = await _categories.GetByIdAsync(id.Value, ct);
        if (entity is null || entity.TenantId != tenant.Value || entity.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l["entity.notFound", _l["entities.expenseCategory"]]);

        if (request.RowVersion > 0 && request.RowVersion != entity.Version)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.expenseCategoryChanged"]);

        var legalEntity = await _legalEntities.GetByIdAsync(tenant.Value, entity.LegalEntityId, ct);
        if (!legalEntity.IsSuccess || !legalEntity.Value.IsActive)
            return Error.NotFound(ErrorCodes.NotFound, _l["finance.accountLegalEntityInvalid"]);

        if (!request.IsActive && entity.IsActive && await _categories.HasActiveChildrenAsync(tenant.Value, entity.Id, ct))
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.expenseCategoryHasChildren"]);

        var validated = await ExpenseCategoryCommandSupport.ValidateCategoryFieldsAsync(
            _accounts,
            _categories,
            _ids,
            _l,
            tenant.Value,
            entity.LegalEntityId,
            entity.Id,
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
        if (await _categories.ExistsByCodeAsync(tenant.Value, entity.LegalEntityId, code, entity.Id, ct))
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.expenseCategoryCodeConflict"]);

        entity.Code = code;
        entity.NameEn = request.NameEn.Trim();
        entity.NameAr = request.NameAr.Trim();
        entity.Description = FinanceHandlerSupport.NormalizeOptional(request.Description, 500);
        entity.ParentCategoryId = validated.Value.ParentId;
        entity.DefaultExpenseAccountId = validated.Value.AccountId;
        entity.IsActive = request.IsActive;
        entity.Version++;
        _categories.Update(entity);

        return await SaveAsync(ct);
    }

    public async Task<Result> Handle(
        ToggleExpenseCategoryStatusCommand request,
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

        var id = _ids.TryDecrypt(request.Id ?? string.Empty);
        if (!id.HasValue || id == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.invalidId"]);

        var entity = await _categories.GetByIdAsync(id.Value, ct);
        if (entity is null || entity.TenantId != tenant.Value || entity.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l["entity.notFound", _l["entities.expenseCategory"]]);

        if (request.RowVersion.HasValue && request.RowVersion.Value > 0 && request.RowVersion.Value != entity.Version)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.expenseCategoryChanged"]);

        if (!request.IsActive && entity.IsActive && await _categories.HasActiveChildrenAsync(tenant.Value, entity.Id, ct))
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.expenseCategoryHasChildren"]);

        entity.IsActive = request.IsActive;
        entity.Version++;
        _categories.Update(entity);
        return await SaveAsync(ct);
    }

    private async Task<Result> SaveAsync(CancellationToken ct)
    {
        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }
        catch (DbUpdateException ex)
            when (_unitOfWork.IsUniqueConstraintViolation(ex, FinanceUniqueConstraint.ExpenseCategoryCode))
        {
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.expenseCategoryCodeConflict"]);
        }
        catch (DbUpdateConcurrencyException)
        {
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.expenseCategoryChanged"]);
        }
    }
}
