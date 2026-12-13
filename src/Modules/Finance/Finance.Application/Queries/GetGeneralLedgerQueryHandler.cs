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

/// <summary>Handles General Ledger projections derived from posted journal entries.</summary>
public sealed class GetGeneralLedgerQueryHandler
    : IRequestHandler<GetGeneralLedgerQuery, Result<GeneralLedgerResponse>>
{
    private readonly IJournalEntryRepository _journals;
    private readonly IAccountingPeriodRepository _periods;
    private readonly IAccountingAccountRepository _accounts;
    private readonly ILegalEntityReader _legalEntities;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _localizer;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly IIdEncryptionService _ids;
    private readonly SecureIdMapper _idMapper;

    public GetGeneralLedgerQueryHandler(
        IJournalEntryRepository journals,
        IAccountingPeriodRepository periods,
        IAccountingAccountRepository accounts,
        ILegalEntityReader legalEntities,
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
        _legalEntities = legalEntities;
        _currentUser = currentUser;
        _localizer = localizer;
        _scope = scope;
        _ids = ids;
        _idMapper = idMapper;
    }

    public async Task<Result<GeneralLedgerResponse>> Handle(
        GetGeneralLedgerQuery request,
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
        var accountId = _ids.TryDecrypt(request.AccountingAccountId ?? string.Empty);
        if (!legalEntityId.HasValue || legalEntityId == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, _localizer["finance.invalidId"]);
        if (!accountId.HasValue || accountId == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, _localizer["finance.journalAccountInvalid"]);

        var legalEntity = await _legalEntities.GetByIdAsync(tenant.Value, legalEntityId.Value, ct);
        if (!legalEntity.IsSuccess || legalEntity.Value.TenantId != tenant.Value)
            return Error.NotFound(ErrorCodes.NotFound, _localizer["finance.recordNotFound"]);

        var account = await _accounts.GetByIdAsync(accountId.Value, ct);
        if (
            account is null
            || account.TenantId != tenant.Value
            || account.LegalEntityId != legalEntityId.Value
            || account.IsDeleted
        )
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                _localizer["entity.notFound", _localizer["entities.accountingAccount"]]
            );
        }

        if (request.FromDate.HasValue && request.ToDate.HasValue && request.FromDate.Value > request.ToDate.Value)
            return Error.Validation(ErrorCodes.InvalidFormat, _localizer["finance.invalidDateRange"]);

        DateOnly? effectiveFrom = request.FromDate;
        DateOnly? effectiveTo = request.ToDate;

        if (!string.IsNullOrWhiteSpace(request.AccountingPeriodId))
        {
            var periodId = _ids.TryDecrypt(request.AccountingPeriodId);
            if (!periodId.HasValue || periodId == Guid.Empty)
                return Error.Validation(ErrorCodes.InvalidFormat, _localizer["finance.journalPeriodInvalid"]);

            var period = await _periods.GetByIdAsync(periodId.Value, ct);
            if (
                period is null
                || period.TenantId != tenant.Value
                || period.LegalEntityId != legalEntityId.Value
                || period.IsDeleted
            )
            {
                return Error.NotFound(
                    ErrorCodes.NotFound,
                    _localizer["entity.notFound", _localizer["entities.accountingPeriod"]]
                );
            }

            effectiveFrom =
                effectiveFrom.HasValue && effectiveFrom.Value > period.StartDate
                    ? effectiveFrom.Value
                    : period.StartDate;
            effectiveTo =
                effectiveTo.HasValue && effectiveTo.Value < period.EndDate
                    ? effectiveTo.Value
                    : period.EndDate;
        }

        if (effectiveFrom.HasValue && effectiveTo.HasValue && effectiveFrom.Value > effectiveTo.Value)
            return Error.Validation(ErrorCodes.InvalidFormat, _localizer["finance.invalidDateRange"]);

        var branchId = DecryptOptionalGuid(request.BranchId, out var branchValid);
        var departmentId = DecryptOptionalGuid(request.DepartmentId, out var departmentValid);
        if (!branchValid || !departmentValid)
            return Error.Validation(ErrorCodes.InvalidFormat, _localizer["finance.invalidId"]);

        decimal openingDebitTotal = 0m;
        decimal openingCreditTotal = 0m;
        if (effectiveFrom.HasValue)
        {
            var openingTotals = await _journals.GetPostedAccountBalancesBeforeDateAsync(
                tenant.Value,
                legalEntityId.Value,
                effectiveFrom.Value,
                accountId.Value,
                branchId,
                departmentId,
                ct
            );
            foreach (var row in openingTotals)
            {
                openingDebitTotal += row.TotalDebit;
                openingCreditTotal += row.TotalCredit;
            }
        }

        var openingBalance = SignedDelta(account.NormalBalance, openingDebitTotal, openingCreditTotal);
        var rawMovements = await _journals.GetPostedLedgerLinesAsync(
            tenant.Value,
            legalEntityId.Value,
            accountId.Value,
            effectiveFrom,
            effectiveTo,
            branchId,
            departmentId,
            ct
        );

        var running = openingBalance;
        decimal periodDebitTotal = 0m;
        decimal periodCreditTotal = 0m;
        var computed = new List<GeneralLedgerMovementDto>(rawMovements.Count);

        foreach (var line in rawMovements)
        {
            periodDebitTotal += line.DebitAmount;
            periodCreditTotal += line.CreditAmount;
            running += SignedDelta(account.NormalBalance, line.DebitAmount, line.CreditAmount);

            computed.Add(
                new GeneralLedgerMovementDto(
                    _idMapper.Encrypt(line.JournalEntryId),
                    _idMapper.Encrypt(line.JournalLineId),
                    _idMapper.Encrypt(line.AccountingPeriodId),
                    line.PeriodCode,
                    line.EntryNumber,
                    line.EntryDate,
                    line.PostedAt,
                    line.Description,
                    line.LineDescription,
                    line.CurrencyCode,
                    line.Reference,
                    line.SourceModule,
                    line.SourceReference,
                    (int)line.EntryStatus,
                    line.LineNumber,
                    line.BranchId.HasValue ? _idMapper.Encrypt(line.BranchId.Value) : null,
                    line.DepartmentId.HasValue ? _idMapper.Encrypt(line.DepartmentId.Value) : null,
                    line.DebitAmount,
                    line.CreditAmount,
                    running
                )
            );
        }

        var closingBalance =
            openingBalance + SignedDelta(account.NormalBalance, periodDebitTotal, periodCreditTotal);

        IReadOnlyList<GeneralLedgerMovementDto> filtered = computed;
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            filtered = computed
                .Where(m =>
                    m.EntryNumber.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || m.Description.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || (m.LineDescription?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (m.Reference?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (m.SourceModule?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (m.SourceReference?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                )
                .ToList();
        }

        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 200);
        var pagedItems = filtered.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        var currency = rawMovements.FirstOrDefault()?.CurrencyCode ?? "EGP";

        return new GeneralLedgerResponse(
            _idMapper.Encrypt(legalEntityId.Value),
            _idMapper.Encrypt(accountId.Value),
            account.Code,
            account.NameEn,
            account.NameAr,
            account.AccountType,
            account.NormalBalance,
            effectiveFrom,
            effectiveTo,
            currency,
            openingDebitTotal,
            openingCreditTotal,
            openingBalance,
            periodDebitTotal,
            periodCreditTotal,
            closingBalance,
            filtered.Count,
            page,
            pageSize,
            pagedItems
        );
    }

    private Guid? DecryptOptionalGuid(string? raw, out bool valid)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            valid = true;
            return null;
        }

        var decoded = _ids.TryDecrypt(raw);
        valid = decoded.HasValue && decoded.Value != Guid.Empty;
        return decoded;
    }

    private static decimal SignedDelta(int normalBalance, decimal debit, decimal credit) =>
        normalBalance == (int)AccountingNormalBalance.Credit ? credit - debit : debit - credit;
}
