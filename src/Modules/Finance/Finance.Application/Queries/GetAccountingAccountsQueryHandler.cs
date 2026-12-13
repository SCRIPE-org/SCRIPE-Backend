using Core.Application.Common;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Finance.Application.DTOs;
using Finance.Domain.Interfaces;
using Finance.Application.Commands;
using Core.Application.Localization;
using Finance.Application.Authorization;
using Finance.Domain.Accounting;

namespace Finance.Application.Queries;

/// <summary>
/// Handler for GetAccountingAccountsQuery
/// </summary>
public sealed class GetAccountingAccountsQueryHandler
    : IRequestHandler<GetAccountingAccountsQuery, Result<PagedResult<AccountingAccountListResponse>>>
{
    private readonly IAccountingAccountRepository _repository;
    private readonly IMapper _mapper;
    private readonly ICurrentUser _currentUser;
    private readonly ILegalEntityReader _legalEntities;
    private readonly ILocalizer _localizer;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly IIdEncryptionService _ids;

    public GetAccountingAccountsQueryHandler(
        IAccountingAccountRepository repository,
        IMapper mapper,
        ICurrentUser currentUser,
        ILegalEntityReader legalEntities,
        ILocalizer localizer,
        FinanceOperationalScopeGuard scope,
        IIdEncryptionService ids)
    {
        _repository = repository;
        _mapper = mapper;
        _currentUser = currentUser;
        _legalEntities = legalEntities;
        _localizer = localizer;
        _scope = scope;
        _ids = ids;
    }

    public async Task<Result<PagedResult<AccountingAccountListResponse>>> Handle(
        GetAccountingAccountsQuery request,
        CancellationToken ct)
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(_currentUser, "finance.accounts.view", _localizer);
        if (!tenant.IsSuccess)
            return tenant.Error;
        if (!await _scope.HasTenantWideScopeAsync(tenant.Value, ct))
            return Error.Forbidden(ErrorCodes.Forbidden, _localizer["finance.permissionDenied"]);
        var legalId = _ids.TryDecrypt(request.LegalEntityId ?? string.Empty);
        if (!legalId.HasValue || legalId == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, _localizer["finance.accountLegalIdInvalid"]);
        var parentId = string.IsNullOrWhiteSpace(request.ParentAccountId) ? null : _ids.TryDecrypt(request.ParentAccountId);
        if ((!string.IsNullOrWhiteSpace(request.ParentAccountId) && (!parentId.HasValue || parentId == Guid.Empty)) ||
            (request.RootsOnly && parentId.HasValue) ||
            (request.AccountType.HasValue && !Enum.IsDefined(typeof(AccountingAccountType), request.AccountType.Value)))
            return Error.Validation(ErrorCodes.InvalidFormat, _localizer["finance.accountFilterInvalid"]);
        var legal = await _legalEntities.GetByIdAsync(tenant.Value, legalId.Value, ct);
        if (!legal.IsSuccess)
            return legal.Error;
        var page = Math.Max(request.Page, 1);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);
        var (items, totalCount) = await _repository.GetPagedAsync(
            tenant.Value,
            legalId.Value,
            page,
            pageSize,
            request.Search,
            request.AccountType,
            request.IsActive,
            request.IsPostable,
            parentId,
            request.RootsOnly,
            ct);

        var dtos = items.Select(item => _mapper.Map<AccountingAccountListResponse>(item)).ToList();
        return new PagedResult<AccountingAccountListResponse>(
            dtos,
            totalCount,
            page,
            pageSize);
    }
}
