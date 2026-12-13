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

/// <summary>
/// Handler for DeleteAccountingAccountCommand — allows deleting unused accounts while
/// strictly blocking accounts with child accounts or any posted/active journal references.
/// </summary>
public sealed class DeleteAccountingAccountCommandHandler
    : IRequestHandler<DeleteAccountingAccountCommand, Result>
{
    private readonly IAccountingAccountRepository _repository;
    private readonly IJournalEntryRepository _journals;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IFinanceUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly FinanceOperationalScopeGuard _scope;

    public DeleteAccountingAccountCommandHandler(
        IAccountingAccountRepository repository,
        IJournalEntryRepository journals,
        IIdEncryptionService idEncryption,
        IFinanceUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        FinanceOperationalScopeGuard scope
    )
    {
        _repository = repository;
        _journals = journals;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _scope = scope;
    }

    public async Task<Result> Handle(DeleteAccountingAccountCommand request, CancellationToken ct)
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(
            _currentUser,
            "finance.accounts.delete",
            _l
        );
        if (!tenant.IsSuccess)
            return tenant.Error;
        if (!await _scope.HasTenantWideScopeAsync(tenant.Value, ct))
            return Error.Forbidden(ErrorCodes.Forbidden, _l["finance.permissionDenied"]);

        var idDecrypted = _idEncryption.TryDecrypt(request.Id ?? string.Empty);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("accountingAccount") }]
            );
        }
        var id = idDecrypted.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity is null || entity.IsDeleted || entity.TenantId != tenant.Value)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("accountingAccount"));
        }

        await _repository.TouchTreeGuardAsync(tenant.Value, entity.LegalEntityId, ct);

        if (await _repository.HasChildrenAsync(tenant.Value, id, ct))
        {
            _repository.DiscardTreeGuard(tenant.Value, entity.LegalEntityId);
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.accountHasChildren"]);
        }

        if (
            await _journals.HasPostedLinesForAccountAsync(tenant.Value, id, ct)
            || await _journals.HasLinesForAccountAsync(tenant.Value, id, ct)
        )
        {
            _repository.DiscardTreeGuard(tenant.Value, entity.LegalEntityId);
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.accountHasPostedEntries"]);
        }

        entity.IsDeleted = true;
        entity.DeletedAt = DateTime.UtcNow;
        entity.IsActive = false;
        entity.Version++;
        _repository.Update(entity);

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.accountChanged"]);
        }

        return Result.Success();
    }
}
