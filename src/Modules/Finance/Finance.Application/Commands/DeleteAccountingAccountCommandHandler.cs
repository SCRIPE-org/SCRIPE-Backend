using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Finance.Application.Abstractions;
using Finance.Domain.Interfaces;
using Finance.Application.Authorization;

namespace Finance.Application.Commands;

/// <summary>
/// Handler for DeleteAccountingAccountCommand
/// </summary>
public sealed class DeleteAccountingAccountCommandHandler : IRequestHandler<DeleteAccountingAccountCommand, Result>
{
    private readonly IAccountingAccountRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IFinanceUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly FinanceOperationalScopeGuard _scope;

    public DeleteAccountingAccountCommandHandler(
        IAccountingAccountRepository repository,
        IIdEncryptionService idEncryption,
        IFinanceUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        FinanceOperationalScopeGuard scope)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _scope = scope;
    }

    public async Task<Result> Handle(DeleteAccountingAccountCommand request, CancellationToken ct)
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(_currentUser, "finance.accounts.delete", _l);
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

        // Account deletion must remain disabled until posted-journal references can be checked.
        return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.accountDeleteUnavailable"]);
    }
}
