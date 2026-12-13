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

/// <summary>Handles posted journal entry drill-down inspection from the General Ledger.</summary>
public sealed class GetGeneralLedgerEntryDetailQueryHandler
    : IRequestHandler<GetGeneralLedgerEntryDetailQuery, Result<JournalEntryResponse>>
{
    private readonly IJournalEntryRepository _journals;
    private readonly IAccountingPeriodRepository _periods;
    private readonly IAccountingAccountRepository _accounts;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _localizer;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly IIdEncryptionService _ids;
    private readonly SecureIdMapper _idMapper;

    public GetGeneralLedgerEntryDetailQueryHandler(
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
        GetGeneralLedgerEntryDetailQuery request,
        CancellationToken ct
    )
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(
            _currentUser,
            "finance.ledger.view",
            _localizer
        );
        if (!tenant.IsSuccess)
            return tenant.Error;
        if (!await _scope.HasTenantWideScopeAsync(tenant.Value, ct))
            return Error.Forbidden(ErrorCodes.Forbidden, _localizer["finance.permissionDenied"]);

        var legalEntityId = _ids.TryDecrypt(request.LegalEntityId ?? string.Empty);
        var entryId = _ids.TryDecrypt(request.JournalEntryId ?? string.Empty);
        if (!legalEntityId.HasValue || legalEntityId == Guid.Empty || !entryId.HasValue || entryId == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, _localizer["finance.invalidId"]);

        var entity = await _journals.GetByIdAsync(entryId.Value, ct);
        if (
            entity is null
            || entity.TenantId != tenant.Value
            || entity.LegalEntityId != legalEntityId.Value
            || entity.IsDeleted
        )
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                _localizer["entity.notFound", _localizer["entities.journalEntry"]]
            );
        }

        if (entity.Status != JournalEntryStatus.Posted && entity.Status != JournalEntryStatus.Reversed)
            return Error.Conflict(ErrorCodes.OperationConflict, _localizer["finance.ledgerEntryNotPosted"]);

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

        return new JournalEntryMappingRule(_idMapper).ToDetailResponse(
            entity,
            period?.Code ?? string.Empty,
            lineDtos
        );
    }
}
