using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Finance.Application.DTOs;
using Finance.Domain.Interfaces;
using Finance.Application.Commands;
using Finance.Application.Authorization;

namespace Finance.Application.Queries;

/// <summary>
/// Handler for GetAccountingAccountByIdQuery
/// </summary>
public sealed class GetAccountingAccountByIdQueryHandler
    : IRequestHandler<GetAccountingAccountByIdQuery, Result<AccountingAccountResponse>>
{
    private readonly IAccountingAccountRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly FinanceOperationalScopeGuard _scope;

    public GetAccountingAccountByIdQueryHandler(
        IAccountingAccountRepository repository,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        ILocalizer localizer,
        ICurrentUser currentUser,
        FinanceOperationalScopeGuard scope)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _l = localizer;
        _currentUser = currentUser;
        _scope = scope;
    }

    public async Task<Result<AccountingAccountResponse>> Handle(
        GetAccountingAccountByIdQuery request,
        CancellationToken ct)
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(_currentUser, "finance.accounts.view", _l);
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

        return _mapper.Map<AccountingAccountResponse>(entity);
    }
}
