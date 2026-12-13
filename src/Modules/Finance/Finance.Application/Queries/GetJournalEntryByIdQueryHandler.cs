using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Authorization;
using Finance.Application.Commands;
using Finance.Application.DTOs;
using Finance.Application.Mapping;
using Finance.Domain.Interfaces;

namespace Finance.Application.Queries;

/// <summary>Handler for GetJournalEntryByIdQuery.</summary>
public sealed class GetJournalEntryByIdQueryHandler
    : IRequestHandler<GetJournalEntryByIdQuery, Result<JournalEntryResponse>>
{
    private readonly IJournalEntryRepository _journals;
    private readonly IAccountingPeriodRepository _periods;
    private readonly IAccountingAccountRepository _accounts;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _localizer;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly IIdEncryptionService _ids;
    private readonly SecureIdMapper _idMapper;

    public GetJournalEntryByIdQueryHandler(
        IJournalEntryRepository journals,
        IAccountingPeriodRepository periods,
        IAccountingAccountRepository accounts,
        ICurrentUser currentUser,
        ILocalizer localizer,
        FinanceOperationalScopeGuard scope,
        IIdEncryptionService ids,
        SecureIdMapper idMapper
    )
    {
        _journals = journals;
        _periods = periods;
        _accounts = accounts;
        _currentUser = currentUser;
        _localizer = localizer;
        _scope = scope;
        _ids = ids;
        _idMapper = idMapper;
    }

    public async Task<Result<JournalEntryResponse>> Handle(
        GetJournalEntryByIdQuery request,
        CancellationToken ct
    )
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(
            _currentUser,
            "finance.journals.view",
            _localizer
        );
        if (!tenant.IsSuccess)
            return tenant.Error;
        if (!await _scope.HasTenantWideScopeAsync(tenant.Value, ct))
            return Error.Forbidden(ErrorCodes.Forbidden, _localizer["finance.permissionDenied"]);

        var id = _ids.TryDecrypt(request.Id ?? string.Empty);
        if (!id.HasValue || id == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, _localizer["finance.invalidId"]);

        var entity = await _journals.GetByIdAsync(id.Value, ct);
        if (entity is null || entity.TenantId != tenant.Value || entity.IsDeleted)
            return Error.NotFound(
                ErrorCodes.NotFound,
                _localizer["entity.notFound", _localizer["entities.journalEntry"]]
            );

        var period = await _periods.GetByIdAsync(entity.AccountingPeriodId, ct);
        var lines = await _journals.GetLinesAsync(tenant.Value, entity.Id, ct);
        var accountIds = lines.Select(l => l.AccountingAccountId).Distinct().ToArray();
        var accountMap = (await _accounts.GetByIdsAsync(tenant.Value, accountIds, ct))
            .ToDictionary(a => a.Id);

        var lineDtos = lines
            .Select(line =>
            {
                accountMap.TryGetValue(line.AccountingAccountId, out var acc);
                return new JournalEntryLineResponse(
                    _idMapper.Encrypt(line.Id),
                    line.LineNumber,
                    _idMapper.Encrypt(line.AccountingAccountId),
                    acc?.Code ?? string.Empty,
                    acc?.NameEn ?? string.Empty,
                    acc?.NameAr ?? string.Empty,
                    line.Description,
                    line.DebitAmount,
                    line.CreditAmount,
                    line.BranchId.HasValue ? _idMapper.Encrypt(line.BranchId.Value) : null,
                    line.DepartmentId.HasValue ? _idMapper.Encrypt(line.DepartmentId.Value) : null
                );
            })
            .ToList();

        var mapper = new JournalEntryMappingRule(_idMapper);
        return mapper.ToDetailResponse(entity, period?.Code ?? string.Empty, lineDtos);
    }
}
