using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Authorization;
using Finance.Application.Commands;
using Finance.Application.DTOs;
using Finance.Domain.Accounting;
using Finance.Domain.Interfaces;

namespace Finance.Application.Queries;

/// <summary>Handler for GetAccountingPeriodsQuery.</summary>
public sealed class GetAccountingPeriodsQueryHandler
    : IRequestHandler<GetAccountingPeriodsQuery, Result<PagedResult<AccountingPeriodListResponse>>>
{
    private readonly IAccountingPeriodRepository _repository;
    private readonly IMapper _mapper;
    private readonly ICurrentUser _currentUser;
    private readonly ILegalEntityReader _legalEntities;
    private readonly ILocalizer _localizer;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly IIdEncryptionService _ids;

    public GetAccountingPeriodsQueryHandler(
        IAccountingPeriodRepository repository,
        IMapper mapper,
        ICurrentUser currentUser,
        ILegalEntityReader legalEntities,
        ILocalizer localizer,
        FinanceOperationalScopeGuard scope,
        IIdEncryptionService ids
    )
    {
        _repository = repository;
        _mapper = mapper;
        _currentUser = currentUser;
        _legalEntities = legalEntities;
        _localizer = localizer;
        _scope = scope;
        _ids = ids;
    }

    public async Task<Result<PagedResult<AccountingPeriodListResponse>>> Handle(
        GetAccountingPeriodsQuery request,
        CancellationToken ct
    )
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(
            _currentUser,
            "finance.periods.view",
            _localizer
        );
        if (!tenant.IsSuccess)
            return tenant.Error;
        if (!await _scope.HasTenantWideScopeAsync(tenant.Value, ct))
            return Error.Forbidden(ErrorCodes.Forbidden, _localizer["finance.permissionDenied"]);

        var legalId = _ids.TryDecrypt(request.LegalEntityId ?? string.Empty);
        if (!legalId.HasValue || legalId == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, _localizer["finance.accountLegalIdInvalid"]);

        AccountingPeriodStatus? statusFilter = null;
        if (request.Status.HasValue)
        {
            if (!Enum.IsDefined(typeof(AccountingPeriodStatus), request.Status.Value))
                return Error.Validation(ErrorCodes.InvalidFormat, _localizer["finance.periodInvalidFields"]);
            statusFilter = (AccountingPeriodStatus)request.Status.Value;
        }

        var legalEntity = await _legalEntities.GetByIdAsync(tenant.Value, legalId.Value, ct);
        if (!legalEntity.IsSuccess)
            return Error.NotFound(ErrorCodes.NotFound, _localizer["finance.periodLegalEntityInvalid"]);

        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);
        var (items, totalCount) = await _repository.GetPagedAsync(
            tenant.Value,
            legalId.Value,
            page,
            pageSize,
            request.Search,
            request.FiscalYear,
            statusFilter,
            ct
        );

        var dtos = items.Select(x => _mapper.Map<AccountingPeriodListResponse>(x)).ToList();
        return new PagedResult<AccountingPeriodListResponse>(dtos, totalCount, page, pageSize);
    }
}
