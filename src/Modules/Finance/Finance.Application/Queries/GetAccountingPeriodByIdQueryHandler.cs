using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Authorization;
using Finance.Application.Commands;
using Finance.Application.DTOs;
using Finance.Domain.Interfaces;

namespace Finance.Application.Queries;

/// <summary>Handler for GetAccountingPeriodByIdQuery.</summary>
public sealed class GetAccountingPeriodByIdQueryHandler
    : IRequestHandler<GetAccountingPeriodByIdQuery, Result<AccountingPeriodResponse>>
{
    private readonly IAccountingPeriodRepository _repository;
    private readonly IMapper _mapper;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _localizer;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly IIdEncryptionService _ids;

    public GetAccountingPeriodByIdQueryHandler(
        IAccountingPeriodRepository repository,
        IMapper mapper,
        ICurrentUser currentUser,
        ILocalizer localizer,
        FinanceOperationalScopeGuard scope,
        IIdEncryptionService ids
    )
    {
        _repository = repository;
        _mapper = mapper;
        _currentUser = currentUser;
        _localizer = localizer;
        _scope = scope;
        _ids = ids;
    }

    public async Task<Result<AccountingPeriodResponse>> Handle(
        GetAccountingPeriodByIdQuery request,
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

        var id = _ids.TryDecrypt(request.Id ?? string.Empty);
        if (!id.HasValue || id == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, _localizer["finance.invalidId"]);

        var entity = await _repository.GetByIdAsync(id.Value, ct);
        if (entity is null || entity.TenantId != tenant.Value || entity.IsDeleted)
            return Error.NotFound(
                ErrorCodes.NotFound,
                _localizer["entity.notFound", _localizer["entities.accountingPeriod"]]
            );

        return _mapper.Map<AccountingPeriodResponse>(entity);
    }
}
