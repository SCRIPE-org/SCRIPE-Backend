using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Authorization;
using Finance.Application.Commands;
using Finance.Application.DTOs;
using Finance.Application.Mapping;
using Finance.Domain.Accounting;
using Finance.Domain.Interfaces;

namespace Finance.Application.Queries;

/// <summary>Handler for GetJournalEntriesQuery.</summary>
public sealed class GetJournalEntriesQueryHandler
    : IRequestHandler<GetJournalEntriesQuery, Result<PagedResult<JournalEntryListResponse>>>
{
    private readonly IJournalEntryRepository _journals;
    private readonly IAccountingPeriodRepository _periods;
    private readonly ICurrentUser _currentUser;
    private readonly ILegalEntityReader _legalEntities;
    private readonly ILocalizer _localizer;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly IIdEncryptionService _ids;
    private readonly SecureIdMapper _idMapper;

    public GetJournalEntriesQueryHandler(
        IJournalEntryRepository journals,
        IAccountingPeriodRepository periods,
        ICurrentUser currentUser,
        ILegalEntityReader legalEntities,
        ILocalizer localizer,
        FinanceOperationalScopeGuard scope,
        IIdEncryptionService ids,
        SecureIdMapper idMapper
    )
    {
        _journals = journals;
        _periods = periods;
        _currentUser = currentUser;
        _legalEntities = legalEntities;
        _localizer = localizer;
        _scope = scope;
        _ids = ids;
        _idMapper = idMapper;
    }

    public async Task<Result<PagedResult<JournalEntryListResponse>>> Handle(
        GetJournalEntriesQuery request,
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

        var legalId = _ids.TryDecrypt(request.LegalEntityId ?? string.Empty);
        if (!legalId.HasValue || legalId == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, _localizer["finance.accountLegalIdInvalid"]);

        Guid? periodFilter = null;
        if (!string.IsNullOrWhiteSpace(request.AccountingPeriodId))
        {
            var decryptedPeriod = _ids.TryDecrypt(request.AccountingPeriodId);
            if (!decryptedPeriod.HasValue || decryptedPeriod == Guid.Empty)
                return Error.Validation(ErrorCodes.InvalidFormat, _localizer["finance.invalidId"]);
            periodFilter = decryptedPeriod.Value;
        }

        JournalEntryStatus? statusFilter = null;
        if (request.Status.HasValue)
        {
            if (!Enum.IsDefined(typeof(JournalEntryStatus), request.Status.Value))
                return Error.Validation(ErrorCodes.InvalidFormat, _localizer["finance.journalInvalidFields"]);
            statusFilter = (JournalEntryStatus)request.Status.Value;
        }

        var legalEntity = await _legalEntities.GetByIdAsync(tenant.Value, legalId.Value, ct);
        if (!legalEntity.IsSuccess)
            return Error.NotFound(ErrorCodes.NotFound, _localizer["finance.accountLegalEntityInvalid"]);

        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);
        var (items, totalCount) = await _journals.GetPagedAsync(
            tenant.Value,
            legalId.Value,
            page,
            pageSize,
            request.Search,
            periodFilter,
            statusFilter,
            ct
        );

        var periodIds = items.Select(x => x.AccountingPeriodId).Distinct().ToArray();
        var periodCodes = (await _periods.GetByIdsAsync(tenant.Value, periodIds, ct))
            .ToDictionary(p => p.Id, p => p.Code);

        var mapper = new JournalEntryMappingRule(_idMapper);
        var dtos = items
            .Select(item =>
                mapper.ToListResponse(
                    item,
                    periodCodes.TryGetValue(item.AccountingPeriodId, out var code) ? code : string.Empty
                )
            )
            .ToList();

        return new PagedResult<JournalEntryListResponse>(dtos, totalCount, page, pageSize);
    }
}
