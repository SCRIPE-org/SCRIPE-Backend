using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Finance.Application.Abstractions;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Finance.Domain.Accounting;
using Microsoft.EntityFrameworkCore;
using Finance.Application.Authorization;

namespace Finance.Application.Commands;

/// <summary>
/// Handler for CreateAccountingAccountCommand
/// </summary>
public sealed class CreateAccountingAccountCommandHandler : IRequestHandler<CreateAccountingAccountCommand, Result<string>>
{
    private readonly IAccountingAccountRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IFinanceUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly ILegalEntityReader _legalEntities;
    private readonly FinanceOperationalScopeGuard _scope;

    public CreateAccountingAccountCommandHandler(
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

    public async Task<Result<string>> Handle(CreateAccountingAccountCommand request, CancellationToken ct)
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(_currentUser, "finance.accounts.create", _l);
        if (!tenant.IsSuccess)
            return tenant.Error;
        if (!await _scope.HasTenantWideScopeAsync(tenant.Value, ct))
            return Error.Forbidden(ErrorCodes.Forbidden, _l["finance.permissionDenied"]);

        var legalId = _idEncryption.TryDecrypt(request.LegalEntityId ?? string.Empty);
        var parentId = string.IsNullOrWhiteSpace(request.ParentAccountId) ? null : _idEncryption.TryDecrypt(request.ParentAccountId);

        if (string.IsNullOrWhiteSpace(request.Code) || request.Code.Trim().Length > 50 ||
            string.IsNullOrWhiteSpace(request.NameEn) || request.NameEn.Trim().Length > 200 ||
            string.IsNullOrWhiteSpace(request.NameAr) || request.NameAr.Trim().Length > 200 ||
            !legalId.HasValue || legalId == Guid.Empty ||
            (!string.IsNullOrWhiteSpace(request.ParentAccountId) && (!parentId.HasValue || parentId == Guid.Empty)) ||
            !Enum.IsDefined(typeof(AccountingAccountType), request.AccountType) ||
            !Enum.IsDefined(typeof(AccountingNormalBalance), request.NormalBalance))
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.accountInvalidFields"]);

        var legalEntity = await _legalEntities.GetByIdAsync(tenant.Value, legalId.Value, ct);
        if (!legalEntity.IsSuccess || !legalEntity.Value.IsActive)
            return Error.NotFound(ErrorCodes.NotFound, _l["finance.accountLegalEntityInvalid"]);

        // Touch the shared version before reading the hierarchy. Its save is atomic with the account.
        await _repository.TouchTreeGuardAsync(tenant.Value, legalId.Value, ct);

        if (parentId.HasValue)
        {
            var parent = await _repository.GetByIdAsync(parentId.Value, ct);
            if (parent is null || parent.IsDeleted || !parent.IsActive || parent.IsPostable ||
                parent.TenantId != tenant.Value || parent.LegalEntityId != legalId.Value ||
                parent.AccountType != request.AccountType)
            {
                _repository.DiscardTreeGuard(tenant.Value, legalId.Value);
                return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.accountParentInvalid"]);
            }
        }

        var code = request.Code.Trim().ToUpperInvariant();
        if (await _repository.CodeExistsAsync(tenant.Value, legalId.Value, code, null, ct))
        {
            _repository.DiscardTreeGuard(tenant.Value, legalId.Value);
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.accountCodeConflict"]);
        }

        var entity = new AccountingAccount
        {
            Id = Guid.NewGuid(),
            TenantId = tenant.Value,
            Code = code,
            NameEn = request.NameEn.Trim(),
            NameAr = request.NameAr.Trim(),
            LegalEntityId = legalId.Value,
            ParentAccountId = parentId,
            AccountType = request.AccountType,
            NormalBalance = request.NormalBalance,
            IsPostable = request.IsPostable,
        };

        await _repository.AddAsync(entity, ct);
        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.accountHierarchyChanged"]);
        }
        catch (DbUpdateException ex) when (_unitOfWork.IsUniqueConstraintViolation(ex, FinanceUniqueConstraint.AccountingAccountCode) || _unitOfWork.IsUniqueConstraintViolation(ex, FinanceUniqueConstraint.AccountingTreeScope))
        {
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.accountCodeOrHierarchyChanged"]);
        }

        return _idEncryption.Encrypt(entity.Id);
    }
}
