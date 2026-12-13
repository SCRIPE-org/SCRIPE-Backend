using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Finance.Application.Abstractions;
using Finance.Domain.Interfaces;
using Finance.Domain.Accounting;
using Microsoft.EntityFrameworkCore;
using Finance.Application.Authorization;

namespace Finance.Application.Commands;

/// <summary>
/// Handler for UpdateAccountingAccountCommand
/// </summary>
public sealed class UpdateAccountingAccountCommandHandler : IRequestHandler<UpdateAccountingAccountCommand, Result>
{
    private readonly IAccountingAccountRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IFinanceUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly ILegalEntityReader _legalEntities;
    private readonly FinanceOperationalScopeGuard _scope;

    public UpdateAccountingAccountCommandHandler(
        IAccountingAccountRepository repository,
        IIdEncryptionService idEncryption,
        IFinanceUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        ILegalEntityReader legalEntities,
        FinanceOperationalScopeGuard scope)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _legalEntities = legalEntities;
        _scope = scope;
    }

    public async Task<Result> Handle(UpdateAccountingAccountCommand request, CancellationToken ct)
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(_currentUser, "finance.accounts.update", _l);
        if (!tenant.IsSuccess)
            return tenant.Error;
        if (!await _scope.HasTenantWideScopeAsync(tenant.Value, ct))
            return Error.Forbidden(ErrorCodes.Forbidden, _l["finance.permissionDenied"]);

        var idDecrypted = _idEncryption.TryDecrypt(request.Id);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("accountingAccount") }]);
        }
        var id = idDecrypted.Value;


        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted || entity.TenantId != tenant.Value)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("accountingAccount"));
        }

        if (request.RowVersion < 1 || request.RowVersion != entity.Version)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.accountChanged"]);


        var legalId = _idEncryption.TryDecrypt(request.LegalEntityId ?? string.Empty);
        var parentId = string.IsNullOrWhiteSpace(request.ParentAccountId) ? null : _idEncryption.TryDecrypt(request.ParentAccountId);
        if (!legalId.HasValue || legalId.Value != entity.LegalEntityId ||
            (!string.IsNullOrWhiteSpace(request.ParentAccountId) && (!parentId.HasValue || parentId == Guid.Empty)) ||
            string.IsNullOrWhiteSpace(request.Code) || request.Code.Trim().Length > 50 ||
            string.IsNullOrWhiteSpace(request.NameEn) || request.NameEn.Trim().Length > 200 ||
            string.IsNullOrWhiteSpace(request.NameAr) || request.NameAr.Trim().Length > 200 ||
            !Enum.IsDefined(typeof(AccountingAccountType), request.AccountType) ||
            !Enum.IsDefined(typeof(AccountingNormalBalance), request.NormalBalance))
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.accountInvalidFields"]);

        var legalEntity = await _legalEntities.GetByIdAsync(tenant.Value, entity.LegalEntityId, ct);
        if (!legalEntity.IsSuccess || !legalEntity.Value.IsActive)
            return Error.NotFound(ErrorCodes.NotFound, _l["finance.accountLegalEntityInvalid"]);

        await _repository.TouchTreeGuardAsync(tenant.Value, entity.LegalEntityId, ct);

        if ((request.IsPostable || request.AccountType != entity.AccountType) &&
            await _repository.HasChildrenAsync(tenant.Value, entity.Id, ct))
        {
            _repository.DiscardTreeGuard(tenant.Value, entity.LegalEntityId);
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.accountHasChildren"]);
        }

        if (!request.IsActive && entity.IsActive &&
            await _repository.HasActiveChildrenAsync(tenant.Value, entity.Id, ct))
        {
            _repository.DiscardTreeGuard(tenant.Value, entity.LegalEntityId);
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.accountHasChildren"]);
        }

        var visited = new HashSet<Guid> { entity.Id };
        var nextParent = parentId;
        while (nextParent.HasValue)
        {
            if (!visited.Add(nextParent.Value) || visited.Count > 100)
            {
                _repository.DiscardTreeGuard(tenant.Value, entity.LegalEntityId);
                return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.accountHierarchyInvalid"]);
            }
            var parent = await _repository.GetByIdAsync(nextParent.Value, ct);
            if (parent is null || parent.IsDeleted || !parent.IsActive || parent.IsPostable ||
                parent.TenantId != tenant.Value || parent.LegalEntityId != entity.LegalEntityId ||
                parent.AccountType != request.AccountType)
            {
                _repository.DiscardTreeGuard(tenant.Value, entity.LegalEntityId);
                return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.accountParentInvalid"]);
            }
            nextParent = parent.ParentAccountId;
        }

        var code = request.Code.Trim().ToUpperInvariant();
        if (await _repository.CodeExistsAsync(tenant.Value, entity.LegalEntityId, code, entity.Id, ct))
        {
            _repository.DiscardTreeGuard(tenant.Value, entity.LegalEntityId);
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.accountCodeConflict"]);
        }

        entity.Code = code;
        entity.NameEn = request.NameEn.Trim();
        entity.NameAr = request.NameAr.Trim();
        entity.ParentAccountId = parentId;
        entity.AccountType = request.AccountType;
        entity.NormalBalance = request.NormalBalance;
        entity.IsPostable = request.IsPostable;
        entity.IsActive = request.IsActive;
        entity.Version++;

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.accountChanged"]);
        }
        catch (DbUpdateException ex) when (_unitOfWork.IsUniqueConstraintViolation(ex, FinanceUniqueConstraint.AccountingAccountCode) || _unitOfWork.IsUniqueConstraintViolation(ex, FinanceUniqueConstraint.AccountingTreeScope))
        {
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.accountCodeOrHierarchyChanged"]);
        }
        return Result.Success();
    }
}
